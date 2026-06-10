namespace MmsShared
{
    public class HuffmanCompression
    {
        private class Node
        {
            public byte Symbol { get; set; }
            public int Frequency { get; set; }
            public Node? Left { get; set; }
            public Node? Right { get; set; }
            public bool IsLeaf => Left == null && Right == null;
        }

        private static Node BuildTree(int[] frequencies)
        {
            var nodes = frequencies.Select((f, i) => new { f, i })
                .Where(x => x.f > 0)
                .Select(x => new Node { Symbol = (byte)x.i, Frequency = x.f })
                .ToList();

            if (nodes.Count == 0) return new Node();
            if (nodes.Count == 1)
                nodes.Add(new Node { Symbol = (nodes[0].Symbol == 0 ? (byte)1 : (byte)0), Frequency = 0 });

            while (nodes.Count > 1)
            {
                nodes = nodes.OrderBy(n => n.Frequency).ToList();
                var parent = new Node
                    { Frequency = nodes[0].Frequency + nodes[1].Frequency, Left = nodes[0], Right = nodes[1] };
                nodes.RemoveRange(0, 2);
                nodes.Add(parent);
            }

            return nodes[0];
        }

        public static byte[] Compress(byte[] input, out byte[] metaData)
        {
            if (input == null || input.Length == 0)
            {
                metaData = Array.Empty<byte>();
                return Array.Empty<byte>();
            }

            int[] frequencies = new int[256];
            foreach (var b in input) frequencies[b]++;

            Node root = BuildTree(frequencies);
            var codeMap = new Dictionary<byte, string>();
            BuildCodeMap(root, "", codeMap);

            using var msMeta = new MemoryStream();
            using var writer = new BinaryWriter(msMeta);
            foreach (var f in frequencies) writer.Write(f);
            metaData = msMeta.ToArray();

            using var msBits = new MemoryStream();
            byte currentByte = 0;
            int bitPos = 0;

            foreach (var b in input)
            {
                foreach (char c in codeMap[b])
                {
                    if (c == '1') currentByte |= (byte)(1 << (7 - bitPos));
                    if (++bitPos == 8)
                    {
                        msBits.WriteByte(currentByte);
                        currentByte = 0;
                        bitPos = 0;
                    }
                }
            }

            if (bitPos > 0) msBits.WriteByte(currentByte);

            return msBits.ToArray();
        }

        private static void BuildCodeMap(Node node, string currentCode, Dictionary<byte, string> codeMap)
        {
            if (node.IsLeaf)
            {
                codeMap[node.Symbol] = currentCode;
                return;
            }

            if (node.Left != null) BuildCodeMap(node.Left, currentCode + "0", codeMap);
            if (node.Right != null) BuildCodeMap(node.Right, currentCode + "1", codeMap);
        }

        public static byte[] Decompress(byte[] input, byte[] metaData, int originalLength)
        {
            if (input == null || input.Length == 0 || originalLength == 0) return Array.Empty<byte>();
            if (metaData == null || metaData.Length != 1024)
                throw new InvalidDataException("Invalid Huffman metadata.");

            int[] frequencies = new int[256];
            using (var reader = new BinaryReader(new MemoryStream(metaData)))
                for (int i = 0; i < 256; i++)
                    frequencies[i] = reader.ReadInt32();

            Node root = BuildTree(frequencies);
            byte[] output = new byte[originalLength];
            int outIndex = 0;
            Node? currentNode = root;

            foreach (var b in input)
            {
                for (int i = 7; i >= 0 && outIndex < originalLength; i--)
                {
                    currentNode = ((b >> i) & 1) == 1 ? currentNode?.Right : currentNode?.Left;
                    if (currentNode != null && currentNode.IsLeaf)
                    {
                        output[outIndex++] = currentNode.Symbol;
                        currentNode = root;
                    }
                }
            }

            return output;
        }
    }
}