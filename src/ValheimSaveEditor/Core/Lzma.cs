namespace VSE.Core;

/// <summary>
/// Small LZMA (LZMA1) decoder for Unity asset bundle blocks: 5 property bytes followed by the raw stream.
/// The output size is known from the bundle, so the dictionary is simply the output buffer.
/// </summary>
public static class Lzma
{
    public static byte[] Decode(byte[] src, int outSize)
    {
        if (src.Length < 5) throw new InvalidDataException("lzma header");
        int d = src[0]; if (d >= 9 * 5 * 5) throw new InvalidDataException("lzma props");
        int lc = d % 9; d /= 9; int lp = d % 5, pb = d / 5;
        var rc = new Range(src, 5);
        var o = new byte[outSize]; int op = 0;

        var isMatch = P(12 << 4); var isRep = P(12); var isRepG0 = P(12); var isRepG1 = P(12); var isRepG2 = P(12); var isRep0Long = P(12 << 4);
        var literal = P(0x300 << (lc + lp));
        var posSlot = P(4 << 6); var posDec = P(115); var align = P(16);
        var lenDec = new Len(); var repLenDec = new Len();
        int state = 0; uint rep0 = 0, rep1 = 0, rep2 = 0, rep3 = 0;
        int pbMask = (1 << pb) - 1, lpMask = (1 << lp) - 1;

        while (op < outSize)
        {
            int posState = op & pbMask;
            if (rc.Bit(isMatch, (state << 4) + posState) == 0)
            {
                int prev = op > 0 ? o[op - 1] : 0;
                int bas = 0x300 * (((op & lpMask) << lc) + (prev >> (8 - lc)));
                int sym = 1;
                if (state >= 7)
                {
                    int mbyte = o[op - (int)rep0 - 1];
                    do
                    {
                        int mb = (mbyte >> 7) & 1; mbyte <<= 1;
                        int bit = rc.Bit(literal, bas + ((1 + mb) << 8) + sym);
                        sym = (sym << 1) | bit;
                        if (mb != bit) break;
                    } while (sym < 0x100);
                }
                while (sym < 0x100) sym = (sym << 1) | rc.Bit(literal, bas + sym);
                o[op++] = (byte)sym;
                state = state < 4 ? 0 : state < 10 ? state - 3 : state - 6;
                continue;
            }
            int len;
            if (rc.Bit(isRep, state) != 0)
            {
                if (op == 0) throw new InvalidDataException("lzma rep at start");
                if (rc.Bit(isRepG0, state) == 0)
                {
                    if (rc.Bit(isRep0Long, (state << 4) + posState) == 0)
                    {
                        state = state < 7 ? 9 : 11;
                        o[op] = o[op - (int)rep0 - 1]; op++;
                        continue;
                    }
                }
                else
                {
                    uint dist;
                    if (rc.Bit(isRepG1, state) == 0) dist = rep1;
                    else
                    {
                        if (rc.Bit(isRepG2, state) == 0) dist = rep2;
                        else { dist = rep3; rep3 = rep2; }
                        rep2 = rep1;
                    }
                    rep1 = rep0; rep0 = dist;
                }
                len = repLenDec.Decode(rc, posState);
                state = state < 7 ? 8 : 11;
            }
            else
            {
                rep3 = rep2; rep2 = rep1; rep1 = rep0;
                len = lenDec.Decode(rc, posState);
                state = state < 7 ? 7 : 10;
                int slot = rc.Tree(posSlot, Math.Min(len, 3) << 6, 6);
                if (slot < 4) rep0 = (uint)slot;
                else
                {
                    int direct = (slot >> 1) - 1;
                    uint dist = (uint)((2 | (slot & 1)) << direct);
                    if (slot < 14) dist += (uint)rc.Reverse(posDec, (int)dist - slot - 1, direct);
                    else
                    {
                        dist += rc.Direct(direct - 4) << 4;
                        dist += (uint)rc.Reverse(align, 0, 4);
                    }
                    rep0 = dist;
                }
                if (rep0 == 0xFFFFFFFF) break; // end marker
                if (rep0 >= op) throw new InvalidDataException("lzma distance");
            }
            len += 2;
            int from = op - (int)rep0 - 1;
            for (int i = 0; i < len && op < outSize; i++) o[op++] = o[from + i];
        }
        return o;
    }

    private static ushort[] P(int n) { var a = new ushort[n]; Array.Fill(a, (ushort)1024); return a; }

    private sealed class Len
    {
        private readonly ushort[] _c = P(2), _low = P(16 << 3), _mid = P(16 << 3), _high = P(256);
        public int Decode(Range rc, int posState)
        {
            if (rc.Bit(_c, 0) == 0) return rc.Tree(_low, posState << 3, 3);
            if (rc.Bit(_c, 1) == 0) return 8 + rc.Tree(_mid, posState << 3, 3);
            return 16 + rc.Tree(_high, 0, 8);
        }
    }

    private sealed class Range
    {
        private readonly byte[] _s; private int _p; private uint _range = 0xFFFFFFFF, _code;
        public Range(byte[] s, int p)
        {
            _s = s; _p = p + 1; // first byte is always 0
            for (int i = 0; i < 4; i++) _code = (_code << 8) | Next();
        }
        private uint Next() => _p < _s.Length ? _s[_p++] : 0u;
        private void Norm() { if (_range < (1u << 24)) { _range <<= 8; _code = (_code << 8) | Next(); } }

        public int Bit(ushort[] probs, int i)
        {
            uint bound = (_range >> 11) * probs[i];
            if (_code < bound) { _range = bound; probs[i] += (ushort)((2048 - probs[i]) >> 5); Norm(); return 0; }
            _range -= bound; _code -= bound; probs[i] -= (ushort)(probs[i] >> 5); Norm(); return 1;
        }
        public int Tree(ushort[] probs, int bas, int bits)
        {
            int m = 1;
            for (int i = 0; i < bits; i++) m = (m << 1) + Bit(probs, bas + m);
            return m - (1 << bits);
        }
        public int Reverse(ushort[] probs, int bas, int bits)
        {
            int m = 1, sym = 0;
            for (int i = 0; i < bits; i++) { int b = Bit(probs, bas + m); m = (m << 1) + b; sym |= b << i; }
            return sym;
        }
        public uint Direct(int bits)
        {
            uint r = 0;
            for (int i = 0; i < bits; i++)
            {
                _range >>= 1;
                if (_code >= _range) { _code -= _range; r = (r << 1) | 1; } else r <<= 1;
                Norm();
            }
            return r;
        }
    }
}
