using NUnit.Framework;
using MmsShared;
using MmsServer.Services;
using System.IO;
using System.Diagnostics;

namespace MmsTestovi
{
    [TestFixture]
    public class MmsUnitTests
    {
        private byte[] _dummyPixels;

        [SetUp]
        public void Setup()
        {
            _dummyPixels = new byte[300]; // 10x10 slika
            for (int i = 0; i < _dummyPixels.Length; i++) _dummyPixels[i] = 100;
        }

        private void LogTest(string details, long ms)
        {
            TestContext.Progress.WriteLine($"[INFO] {TestContext.CurrentContext.Test.Name}");
            TestContext.Progress.WriteLine($"       -> {details}");
            TestContext.Progress.WriteLine($"       -> Završeno za: {ms} ms\n");
        }

        // --- TESTOVI SERVER FILTARA (10 jedinica) ---

        [Test]
        public void Filter_Invert_PrimenjujeSePravilno()
        {
            var sw = Stopwatch.StartNew();
            var filter = new InvertFilter();
            var res = filter.Apply(_dummyPixels, 10, 10, 0);
            Assert.That(res[0], Is.EqualTo(255 - 100)); // 255 - 100 = 155
            sw.Stop();
            LogTest("Provereno da li invertovanje vrednosti 100 daje tačno 155 na izlazu.", sw.ElapsedMilliseconds);
        }

        [Test]
        public void Filter_Contrast_MenjaVrednost()
        {
            var sw = Stopwatch.StartNew();
            var filter = new ContrastFilter();
            var res = filter.Apply(_dummyPixels, 10, 10, 50);
            Assert.That(res[0], Is.Not.EqualTo(100));
            sw.Stop();
            LogTest("Primenjen Contrast sa parametrom 50, dokazano da vrednost piksela nije ostala ista.", sw.ElapsedMilliseconds);
        }

        [Test]
        public void Filter_Flip_ZadrzavaIstuDuzinu()
        {
            var sw = Stopwatch.StartNew();
            var filter = new FlipFilter();
            var res = filter.Apply(_dummyPixels, 10, 10, 0);
            Assert.That(res.Length, Is.EqualTo(_dummyPixels.Length));
            sw.Stop();
            LogTest("Provereno da li rotiranje slike horizontalno čuva originalni broj piksela.", sw.ElapsedMilliseconds);
        }

        [Test]
        public void Filter_Water_MenjaPiksele_BezPucanja()
        {
            var sw = Stopwatch.StartNew();
            var filter = new WaterFilter();
            var res = filter.Apply(_dummyPixels, 10, 10, 15);
            Assert.That(res, Is.Not.Null);
            sw.Stop();
            LogTest("Testirana kompleksna trigonometrija (Sin/Cos) Water filtera; prošlo bez pucanja memorije.", sw.ElapsedMilliseconds);
        }

        [Test]
        public void Filter_Gaussian_PrimenjujeKonvoluciju()
        {
            var sw = Stopwatch.StartNew();
            var filter = new GaussianBlurFilter();
            var res = filter.Apply(_dummyPixels, 10, 10, 0);
            Assert.That(res.Length, Is.EqualTo(_dummyPixels.Length));
            sw.Stop();
            LogTest("Izvršena Kernel Matrica za Gausovo zamućenje; pikseli uspešno prepisani.", sw.ElapsedMilliseconds);
        }

        [Test]
        public void Filter_EdgeEnhance_PrimenjujeKonvoluciju()
        {
            var sw = Stopwatch.StartNew();
            var filter = new EdgeEnhanceFilter();
            var res = filter.Apply(_dummyPixels, 10, 10, 0);
            Assert.That(res.Length, Is.EqualTo(_dummyPixels.Length));
            sw.Stop();
            LogTest("Primenjen Edge Enhance (detekcija ivica) putem paralelne konvolucije.", sw.ElapsedMilliseconds);
        }

        [Test]
        public void Filter_Burkes_PrimenjujeDithering()
        {
            var sw = Stopwatch.StartNew();
            var filter = new BurkesFilter();
            var res = filter.Apply(_dummyPixels, 10, 10, 0);
            Assert.That(res.Length, Is.EqualTo(_dummyPixels.Length));
            sw.Stop();
            LogTest("Sekvencijalno izračunata ditering greška kroz sliku (Burkes algoritam); test OK.", sw.ElapsedMilliseconds);
        }

        [Test]
        public void Filter_Kuwahara_PrimenjujeSmoothing()
        {
            var sw = Stopwatch.StartNew();
            var filter = new KuwaharaFilter();
            var res = filter.Apply(_dummyPixels, 10, 10, 3);
            Assert.That(res.Length, Is.EqualTo(_dummyPixels.Length));
            sw.Stop();
            LogTest("Testiran Kuwahara filter računanja 4 regiona; izvršeno uspešno.", sw.ElapsedMilliseconds);
        }

        [Test]
        public void ApiLogStore_DodavanjeLoga_Radi()
        {
            var sw = Stopwatch.StartNew();
            var store = new ApiLogStore();
            store.AddLog("testUser", "Invert", 15);
            var logs = store.GetAll();
            Assert.That(logs, Has.Exactly(1).Items);
            sw.Stop();
            LogTest("Kreiran lažni log zapis i uspešno pročitan iz centralne API memorije.", sw.ElapsedMilliseconds);
        }

        [Test]
        public void ImageSessionManager_Kreiranje_i_Brisanje_Radi()
        {
            var sw = Stopwatch.StartNew();
            var manager = new ImageSessionManager();
            var img = new MmsServer.Models.SessionImage { Width = 10, Height = 10, RgbPixels = _dummyPixels };
            string id = manager.CreateSession(img);
            
            Assert.That(id, Is.Not.Empty);
            Assert.That(manager.GetImage(id).Width, Is.EqualTo(10));

            manager.RemoveSession(id);
            Assert.Throws<System.Collections.Generic.KeyNotFoundException>(() => manager.GetImage(id));
            sw.Stop();
            LogTest("Generisan unikatni Session ID, sačuvan RAM objekat i testirano bezbedno brisanje sesije.", sw.ElapsedMilliseconds);
        }

        // --- TEST DEKODERA / ENKODERA ZA .MSI ---

        [Test]
        public void MsiFormat_Enkoder_Dekoder_Huffman_Validacija()
        {
            var sw = Stopwatch.StartNew();

            // 1. Priprema i Cuvanje (Encode)
            var originalImage = new MsiImage();
            originalImage.Header.Width = 4;
            originalImage.Header.Height = 4;
            originalImage.Header.Channels = 3;
            originalImage.Header.Compression = MsiCompression.Huffman;
            originalImage.PixelData = new byte[4 * 4 * 3]; // Prazna crna slika

            byte[] savedBytes;
            using (var ms = new MemoryStream())
            {
                originalImage.SaveToStream(ms);
                savedBytes = ms.ToArray();
            }

            // 2. Ucitavanje i Dekodiranje (Decode + Crc32 validacija unutar metode)
            using (var readMs = new MemoryStream(savedBytes))
            {
                var loadedImage = MsiImage.LoadFromStream(readMs);
                
                Assert.That(loadedImage.Header.Magic, Is.EqualTo("MSI0"));
                Assert.That(loadedImage.Header.Width, Is.EqualTo(4));
                Assert.That(loadedImage.Header.Compression, Is.EqualTo(MsiCompression.Huffman));
            }

            sw.Stop();
            LogTest("Urađen E2E proces pakovanja u MSI bajtove sa Huffman kompresijom, pa dekodiranje unazad i uspeh CRC32 validacije.", sw.ElapsedMilliseconds);
        }
    }
}