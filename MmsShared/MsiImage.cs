using System.Text;

namespace MmsShared
{
    // Enumeracije prilagođene isključivo neparnim indeksima
    public enum MsiColorSpace : byte
    {
        Linear = 0,
        Rgb = 1,
        Hsv = 3,
    }

    public enum MsiCompression : byte
    {
        None = 0,
        Huffman = 2,
        DownsamplingMpeg2 = 4,
    }

    // Reprezentacija zaglavlja (Header) prema specifikaciji (tačno 28 bajtova)
    public class MsiHeader
    {
        public string Magic { get; set; } = "MSI0"; // 4 bajta (Offset 0) [cite: 33, 34]
        public ushort Version { get; set; } = 0x0001; // 2 bajta (Offset 4) [cite: 36, 37]
        public ushort HeaderLen { get; set; } = 28; // 2 bajta (Offset 6) [cite: 39, 40]
        public uint Width { get; set; } // 4 bajta (Offset 8) [cite: 42, 43]
        public uint Height { get; set; } // 4 bajta (Offset 12) [cite: 45, 46]
        public byte Channels { get; set; } // 1 bajt  (Offset 16) [cite: 48, 49]
        public MsiColorSpace ColorSpace { get; set; } // 1 bajt  (Offset 17) [cite: 51]
        public MsiCompression Compression { get; set; } // 1 bajt  (Offset 18) [cite: 58]
        public byte Reserved { get; set; }  // 1 bajt  (Offset 19) [cite: 67, 68]
        public uint MetaLen { get; set; } // 4 bajta (Offset 20) [cite: 70, 71]
        public uint PixelLen { get; set; } // 4 bajta (Offset 24) [cite: 73, 74]
    }

    // Glavna klasa koja čuva celu sliku u memoriji
    public class MsiImage
    {
        public MsiHeader Header { get; set; }
        public byte[] MetaData { get; set; }
        public byte[] PixelData { get; set; }
        public uint Crc32 { get; set; } // 4 bajta na kraju [cite: 79]

        public MsiImage()
        {
            Header = new MsiHeader();
            MetaData = Array.Empty<byte>();
            PixelData = Array.Empty<byte>();
        }

        // Metoda za upisivanje u binarni stream (enkoder)
        public void SaveToStream(Stream stream)
        {
            // OBAVEZNO ažuriramo dužine u zaglavlju pre upisa da bi odgovarale stvarnim podacima
            Header.MetaLen = (uint)MetaData.Length;
            Header.PixelLen = (uint)PixelData.Length;

            // Koristimo MemoryStream kako bismo lako pokupili sve bajtove pre računanja CRC32
            using (var memoryStream = new MemoryStream())
            {
                using (var writer = new BinaryWriter(memoryStream, Encoding.ASCII, leaveOpen: true))
                {
                    // 1. Upis zaglavlja
                    writer.Write(Encoding.ASCII.GetBytes(Header.Magic));
                    writer.Write(Header.Version);
                    writer.Write(Header.HeaderLen);
                    writer.Write(Header.Width);
                    writer.Write(Header.Height);
                    writer.Write(Header.Channels);
                    writer.Write((byte)Header.ColorSpace);
                    writer.Write((byte)Header.Compression);
                    writer.Write(Header.Reserved);
                    writer.Write(Header.MetaLen);
                    writer.Write(Header.PixelLen);

                    // 2. Upis metapodataka [cite: 76, 77]
                    if (MetaData.Length > 0)
                    {
                        writer.Write(MetaData);
                    }

                    // 3. Upis piksela [cite: 78]
                    if (PixelData.Length > 0)
                    {
                        writer.Write(PixelData);
                    }
                }

                // 4. Računanje CRC32 nad svim prethodnim bajtovima 
                byte[] dataToCrc = memoryStream.ToArray();
                Crc32 = Crc32Algorithm.Compute(dataToCrc);

                // 5. Upis konačnog niza bajtova + CRC32 u pravi stream
                using (var finalWriter = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true))
                {
                    finalWriter.Write(dataToCrc);
                    finalWriter.Write(Crc32); // Dodajemo izračunati CRC32 na sam kraj [cite: 79]
                }
            }
        }

        // Metoda za čitanje iz binarnog stream-a (dekoder)
        public static MsiImage LoadFromStream(Stream stream)
        {
            var image = new MsiImage();
            long initialPos = stream.Position;

            using (var reader = new BinaryReader(stream, Encoding.ASCII, leaveOpen: true))
            {
                // Čitamo sve bajtove pre 4 zadnja bajta (CRC32) radi računanja
                int dataLength = (int)(stream.Length - stream.Position - 4);
                if (dataLength < 0) throw new FormatException("Fajl je prekratak.");
                
                byte[] dataForCrc = reader.ReadBytes(dataLength);
                uint actualCrc = Crc32Algorithm.Compute(dataForCrc);
                uint expectedCrc = reader.ReadUInt32();

                if (expectedCrc != actualCrc)
                {
                    throw new InvalidDataException($"CRC32 validacija nije uspela! Fajl je korumpiran. Očekivano: {expectedCrc}, Dobijeno: {actualCrc}");
                }

                // Vraćamo se na početak da učitamo zaglavlje po protokolu
                stream.Position = initialPos;

                // 1. Čitanje i provera magičnog broja
                byte[] magicBytes = reader.ReadBytes(4);
                string magic = Encoding.ASCII.GetString(magicBytes);

                if (magic != "MSI0")
                {
                    throw new FormatException("Fajl nije validan .msi format! Nedostaje MSI0 magični broj.");
                }

                image.Header.Magic = magic;

                // 2. Čitanje ostatka zaglavlja tačno po ofsetima iz tabele [cite: 36-74]
                image.Header.Version = reader.ReadUInt16();
                image.Header.HeaderLen = reader.ReadUInt16();
                image.Header.Width = reader.ReadUInt32();
                image.Header.Height = reader.ReadUInt32();
                image.Header.Channels = reader.ReadByte();

                if (image.Header.Channels != 1 && image.Header.Channels != 3)
                {
                    throw new FormatException("Nije podržan broj kanala! Dozvoljene vrednosti su 1 i 3."); // [cite: 49]
                }

                image.Header.ColorSpace = (MsiColorSpace)reader.ReadByte();
                image.Header.Compression = (MsiCompression)reader.ReadByte();
                image.Header.Reserved = reader.ReadByte();
                image.Header.MetaLen = reader.ReadUInt32();
                image.Header.PixelLen = reader.ReadUInt32();

                // 3. Čitanje metapodataka na osnovu MetaLen [cite: 70, 71]
                if (image.Header.MetaLen > 0)
                {
                    image.MetaData = reader.ReadBytes((int)image.Header.MetaLen);
                }

                // 4. Čitanje podataka piksela na osnovu PixelLen [cite: 73, 74]
                if (image.Header.PixelLen > 0)
                {
                    image.PixelData = reader.ReadBytes((int)image.Header.PixelLen);
                }

                // 5. Validacija CRC32 sume 
                uint readCrc32 = reader.ReadUInt32();
                image.Crc32 = readCrc32;

                // Računanje CRC-a: Vraćamo se na početak i čitamo [0 .. (CRC pos-1)] bajtova 
                long expectedDataLength = 28 + image.Header.MetaLen + image.Header.PixelLen;
                stream.Position -= (expectedDataLength + 4); // Vrati se na početak
                byte[] dataToVerify = reader.ReadBytes((int)expectedDataLength);

                uint calculatedCrc = Crc32Algorithm.Compute(dataToVerify);

                if (calculatedCrc != readCrc32)
                {
                    throw new InvalidDataException("CRC32 provera nije uspela! .msi fajl je korumpiran."); // 
                }

                // Vrati pokazivač streama na pravi kraj
                stream.Position += 4;
            }

            return image;
        }
    }

    // Helper klasa za brzo računanje CRC32 kontrolne sume
    public static class Crc32Algorithm
    {
        private static readonly uint[] Table;

        static Crc32Algorithm()
        {
            uint poly = 0xedb88320;
            Table = new uint[256];
            for (uint i = 0; i < Table.Length; ++i)
            {
                uint temp = i;
                for (int j = 8; j > 0; --j)
                {
                    if ((temp & 1) == 1)
                        temp = (uint)((temp >> 1) ^ poly);
                    else
                        temp >>= 1;
                }

                Table[i] = temp;
            }
        }

        public static uint Compute(byte[] bytes)
        {
            uint crc = 0xffffffff;
            foreach (var t in bytes)
            {
                byte index = (byte)(((crc) & 0xff) ^ t);
                crc = (uint)((crc >> 8) ^ Table[index]);
            }

            return ~crc;
        }
    }
}