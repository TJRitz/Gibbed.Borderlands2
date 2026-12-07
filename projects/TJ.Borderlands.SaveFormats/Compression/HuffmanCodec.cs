/* TJ.Borderlands.SaveFormats — TJ's own Borderlands save engine.
 *
 * Written clean-room from the format spec (engine/spec) and sample
 * save bytes. Format facts (field numbers, constants, layouts) are
 * facts about Gearbox's formats; the code here is TJ's.
 */

using System;
using System.Collections.Generic;
using System.Linq;

namespace TJ.Borderlands.SaveFormats
{
    /// <summary>
    /// The Huffman layer inside the WillowTwo inner stream.
    ///
    /// Format (spec §BL2/TPS): an MSB-first bit stream. First the
    /// code tree in preorder — internal node = 0 bit, leaf = 1 bit
    /// followed by the 8-bit symbol (MSB first). Then the payload:
    /// 0 = left branch, 1 = right branch, decoded until the
    /// header's plaintext length is reached. Trailing bits after
    /// the last symbol are padding and are ignored by decoders.
    ///
    /// The encoder builds the tree from the plaintext's own byte
    /// frequencies (first-appearance order, stable lowest-first
    /// pairing), which reproduces the encoding existing tools
    /// write; the game accepts any valid tree because the tree
    /// travels inside the stream.
    /// </summary>
    public static class HuffmanCodec
    {
        private sealed class Node
        {
            public byte Symbol;
            public int Frequency;
            public Node Left;
            public Node Right;

            public bool IsLeaf
            {
                get { return this.Left == null && this.Right == null; }
            }
        }

        private sealed class BitReader
        {
            private readonly byte[] _Data;
            public int BitPosition;

            public BitReader(byte[] data)
            {
                this._Data = data;
                this.BitPosition = 0;
            }

            public int ReadBit()
            {
                int byteIndex = this.BitPosition >> 3;
                if (byteIndex >= this._Data.Length)
                {
                    throw new SaveCorruptionException(
                        "huffman stream ends early at bit " + this.BitPosition);
                }
                int bit = (this._Data[byteIndex] >> (7 - (this.BitPosition & 7))) & 1;
                this.BitPosition++;
                return bit;
            }

            public int ReadByte()
            {
                int value = 0;
                for (int i = 0; i < 8; i++)
                {
                    value = (value << 1) | this.ReadBit();
                }
                return value;
            }
        }

        private sealed class BitWriter
        {
            private readonly byte[] _Data;
            public int BitPosition;

            public BitWriter(int byteLength)
            {
                this._Data = new byte[byteLength];
                this.BitPosition = 0;
            }

            public void WriteBit(int bit)
            {
                if (bit != 0)
                {
                    this._Data[this.BitPosition >> 3] |=
                        (byte)(1 << (7 - (this.BitPosition & 7)));
                }
                this.BitPosition++;
            }

            public void WriteByte(int value)
            {
                for (int i = 7; i >= 0; i--)
                {
                    this.WriteBit((value >> i) & 1);
                }
            }

            public byte[] ToArray()
            {
                return this._Data;
            }
        }

        private static Node ReadNode(BitReader reader, ref int nodeCount)
        {
            nodeCount++;
            if (nodeCount > 511)
            {
                throw new SaveCorruptionException(
                    "huffman tree has more than 511 nodes");
            }
            if (reader.ReadBit() == 1)
            {
                return new Node { Symbol = (byte)reader.ReadByte() };
            }
            var node = new Node();
            node.Left = ReadNode(reader, ref nodeCount);
            node.Right = ReadNode(reader, ref nodeCount);
            return node;
        }

        public static byte[] Decode(byte[] input, int outputLength)
        {
            int treeBits;
            int payloadBits;
            return Decode(input, outputLength, out treeBits, out payloadBits);
        }

        public static byte[] Decode(
            byte[] input, int outputLength,
            out int treeBits, out int payloadBits)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }
            if (outputLength < 0)
            {
                throw new SaveCorruptionException(
                    "huffman plaintext length is negative");
            }
            var reader = new BitReader(input);
            int nodeCount = 0;
            var root = ReadNode(reader, ref nodeCount);
            treeBits = reader.BitPosition;

            var output = new byte[outputLength];
            for (int i = 0; i < outputLength; i++)
            {
                var node = root;
                while (node.IsLeaf == false)
                {
                    node = reader.ReadBit() == 0 ? node.Left : node.Right;
                }
                output[i] = node.Symbol;
            }
            payloadBits = reader.BitPosition - treeBits;
            return output;
        }

        /// <summary>
        /// Tree-building tie-break styles observed in the corpus
        /// (spec §BL2/TPS, Huffman). ExistingWriter reproduces the
        /// trees current tools write (18/18 byte-identical).
        /// GameTps reproduces the TPS game trees (2/2). GameBl2
        /// (symbol-ascending order, linear-scan extract-min with
        /// &lt;= so the last minimum wins, parent appended at the
        /// end, first extracted = left child) reproduces the
        /// BL2 game trees on 11/11 — tree and payload bits exact
        /// on every game-written corpus save (13/13 across both
        /// styles). Only the padding bits differ, and game
        /// padding carries stale memory that no writer can
        /// reproduce; decoders ignore it.
        /// </summary>
        public enum TreeStyle
        {
            ExistingWriter,
            GameTps,
            GameBl2,
        }

        private static Node BuildTree(byte[] data, out Dictionary<byte, int> frequencies)
        {
            return BuildTree(data, TreeStyle.ExistingWriter, out frequencies);
        }

        private static Node BuildTree(
            byte[] data, TreeStyle style,
            out Dictionary<byte, int> frequencies)
        {
            frequencies = new Dictionary<byte, int>();
            var order = new List<byte>();
            foreach (var b in data)
            {
                int frequency;
                if (frequencies.TryGetValue(b, out frequency) == false)
                {
                    frequencies[b] = 1;
                    order.Add(b);
                }
                else
                {
                    frequencies[b] = frequency + 1;
                }
            }

            if (style != TreeStyle.ExistingWriter)
            {
                // Both game styles start from symbol-ascending
                // order, not first-appearance.
                order.Sort();
            }

            var nodes = new List<Node>();
            foreach (var symbol in order)
            {
                nodes.Add(new Node { Symbol = symbol, Frequency = frequencies[symbol] });
            }

            while (nodes.Count > 1)
            {
                Node first;
                Node second;
                if (style == TreeStyle.GameBl2)
                {
                    // Linear-scan extract-min with <= : the last
                    // minimum in list order wins each extraction.
                    first = ExtractLastMinimum(nodes);
                    second = ExtractLastMinimum(nodes);
                }
                else
                {
                    // LINQ OrderBy is a stable sort: equal
                    // frequencies keep list order, which is what
                    // makes the pairing deterministic. Parents
                    // append at the end.
                    var ordered = nodes.OrderBy(n => n.Frequency).ToList();
                    first = ordered[0];
                    second = ordered[1];
                    nodes.Remove(first);
                    nodes.Remove(second);
                }
                var parent = new Node
                {
                    Symbol = 0,
                    Frequency = first.Frequency + second.Frequency,
                    Left = first,
                    Right = second,
                };
                nodes.Add(parent);
            }
            return nodes.Count == 0 ? null : nodes[0];
        }

        private static Node ExtractLastMinimum(List<Node> nodes)
        {
            int bestIndex = 0;
            for (int i = 1; i < nodes.Count; i++)
            {
                if (nodes[i].Frequency <= nodes[bestIndex].Frequency)
                {
                    bestIndex = i;
                }
            }
            var node = nodes[bestIndex];
            nodes.RemoveAt(bestIndex);
            return node;
        }

        private static void BuildCodes(
            Node node, List<int> path, Dictionary<byte, int[]> codes)
        {
            if (node.IsLeaf == true)
            {
                codes[node.Symbol] = path.ToArray();
                return;
            }
            path.Add(0);
            BuildCodes(node.Left, path, codes);
            path[path.Count - 1] = 1;
            BuildCodes(node.Right, path, codes);
            path.RemoveAt(path.Count - 1);
        }

        private static void WriteNode(BitWriter writer, Node node)
        {
            if (node.IsLeaf == true)
            {
                writer.WriteBit(1);
                writer.WriteByte(node.Symbol);
                return;
            }
            writer.WriteBit(0);
            WriteNode(writer, node.Left);
            WriteNode(writer, node.Right);
        }

        /// <summary>
        /// Encodes plaintext into a Huffman blob. The output byte
        /// length carries the same slack existing writers emit
        /// (trailing zero padding), so re-encoding a save those
        /// writers produced is byte-identical; decoders ignore the
        /// padding either way.
        /// </summary>
        public static byte[] Encode(byte[] data)
        {
            return Encode(data, TreeStyle.ExistingWriter);
        }

        /// <summary>
        /// Encodes with a chosen tree style. Game styles emit the
        /// game blob length — ceil(bits/8) + 4 — with zero
        /// padding (game padding carries stale memory and cannot
        /// be reproduced; decoders ignore it). ExistingWriter
        /// keeps the slack length current tools emit.
        /// </summary>
        public static byte[] Encode(byte[] data, TreeStyle style)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }
            if (data.Length == 0)
            {
                throw new SaveFormatException(
                    "cannot huffman-encode an empty payload");
            }

            Dictionary<byte, int> frequencies;
            var root = BuildTree(data, style, out frequencies);
            var codes = new Dictionary<byte, int[]>();
            BuildCodes(root, new List<int>(), codes);

            long payloadBits = 0;
            foreach (var pair in frequencies)
            {
                payloadBits += (long)pair.Value * codes[pair.Key].Length;
            }
            int leafCount = frequencies.Count;
            int byteLength;
            if (style == TreeStyle.ExistingWriter)
            {
                long totalBits = leafCount == 1
                    ? 9 + 5000
                    : payloadBits + (leafCount - 1) + 5000;
                byteLength = (int)(1 + totalBits / 8);
            }
            else
            {
                long treeBits = leafCount <= 1 ? 9 : 10L * leafCount - 1;
                byteLength = (int)((treeBits + payloadBits + 7) / 8) + 4;
            }

            var writer = new BitWriter(byteLength);
            WriteNode(writer, root);
            foreach (var b in data)
            {
                var code = codes[b];
                for (int i = 0; i < code.Length; i++)
                {
                    writer.WriteBit(code[i]);
                }
            }
            return writer.ToArray();
        }
    }
}
