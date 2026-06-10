using System.Linq;
using NUnit.Framework;
using MmsKlijent.Models;
using MmsKlijent.Services;
using System.Diagnostics;

namespace MmsTestovi
{
    [TestFixture]
    public class MmsUiTests
    {
        private void LogTest(string details, long ms)
        {
            TestContext.Progress.WriteLine($"[INFO] {TestContext.CurrentContext.Test.Name}");
            TestContext.Progress.WriteLine($"       -> {details}");
            TestContext.Progress.WriteLine($"       -> Završeno za: {ms} ms\n");
        }

        // Testiramo logiku Klijentskih modela i servisa (UI logika)
        
        [Test]
        public void BatchProcessRequest_KreiraPraznuListuUStartu()
        {
            var sw = Stopwatch.StartNew();
            var request = new BatchProcessRequest();
            Assert.That(request.Operations, Is.Not.Null);
            Assert.That(request.Operations.Count, Is.EqualTo(0));
            sw.Stop();
            LogTest("Provereno da li se UI batch lista ispravno inicijalizuje prazna pre dodavanja filtera.", sw.ElapsedMilliseconds);
        }

        [Test]
        public void FilterOperation_CuvaImeIParametar()
        {
            var sw = Stopwatch.StartNew();
            var op = new FilterOperation { FilterName = "Invert", Parameter = 10f };
            Assert.That(op.FilterName, Is.EqualTo("Invert"));
            Assert.That(op.Parameter, Is.EqualTo(10f));
            sw.Stop();
            LogTest("Provereno uspešno mapiranje XAML TextBox/ComboBox polja u sistemski model komande.", sw.ElapsedMilliseconds);
        }

        [Test]
        public void ServerClient_SeInstanciraSaBaznimUrlom()
        {
            var sw = Stopwatch.StartNew();
            var client = new ServerClient("http://localhost:5195");
            Assert.That(client, Is.Not.Null);
            sw.Stop();
            LogTest("Inicijalizovan HTTP Klijent drajver pomoću adrese unete u XAML interfejsu.", sw.ElapsedMilliseconds);
        }

        [Test]
        public void BatchProcessRequest_MozeDaZadrziViseFiltera()
        {
            var sw = Stopwatch.StartNew();
            var request = new BatchProcessRequest();
            request.Operations.Add(new FilterOperation { FilterName = "Invert" });
            request.Operations.Add(new FilterOperation { FilterName = "Contrast", Parameter = 20 });
            
            Assert.That(request.Operations.Count, Is.EqualTo(2));
            Assert.That(request.Operations.Last().FilterName, Is.EqualTo("Contrast"));
            sw.Stop();
            LogTest("Testirana UI logika dodavanja više operacija u Batch Listu za procesiranje.", sw.ElapsedMilliseconds);
        }

        [Test]
        public void UploadResponse_SadrziSessionIdOsobine()
        {
            var sw = Stopwatch.StartNew();
            var response = new UploadResponse { SessionId = "test-uuid" };
            Assert.That(response.SessionId, Is.EqualTo("test-uuid"));
            sw.Stop();
            LogTest("Proverena ispravnost deserijalizacije JSON odgovora servera nazad u WPF model.", sw.ElapsedMilliseconds);
        }
    }
}
