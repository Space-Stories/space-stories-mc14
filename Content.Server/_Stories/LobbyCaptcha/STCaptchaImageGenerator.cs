using System.Security.Cryptography;

namespace Content.Server._Stories.LobbyCaptcha;

public readonly record struct GeneratedCaptcha(
    string Code,
    ushort Width,
    ushort Height,
    byte FrameCount,
    byte Fps,
    byte[] FramesBitPacked);

public static class STCaptchaImageGenerator
{
    private const ushort Width = 140;
    private const ushort Height = 56;
    private const byte FrameCount = 40;
    private const byte Fps = 18;
    private const int CodeLength = 4;
    private const string Alphabet = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ";

    private static readonly Dictionary<char, byte[]> Font = new()
    {
        ['2'] = [0b01110, 0b10001, 0b00001, 0b00110, 0b01000, 0b10000, 0b11111],
        ['3'] = [0b11110, 0b00001, 0b00001, 0b01110, 0b00001, 0b00001, 0b11110],
        ['4'] = [0b00010, 0b00110, 0b01010, 0b10010, 0b11111, 0b00010, 0b00010],
        ['5'] = [0b11111, 0b10000, 0b11110, 0b00001, 0b00001, 0b10001, 0b01110],
        ['6'] = [0b01110, 0b10000, 0b10000, 0b11110, 0b10001, 0b10001, 0b01110],
        ['7'] = [0b11111, 0b00001, 0b00010, 0b00100, 0b01000, 0b01000, 0b01000],
        ['8'] = [0b01110, 0b10001, 0b10001, 0b01110, 0b10001, 0b10001, 0b01110],
        ['9'] = [0b01110, 0b10001, 0b10001, 0b01111, 0b00001, 0b00001, 0b01110],
        ['A'] = [0b01110, 0b10001, 0b10001, 0b11111, 0b10001, 0b10001, 0b10001],
        ['B'] = [0b11110, 0b10001, 0b10001, 0b11110, 0b10001, 0b10001, 0b11110],
        ['C'] = [0b01110, 0b10001, 0b10000, 0b10000, 0b10000, 0b10001, 0b01110],
        ['D'] = [0b11100, 0b10010, 0b10001, 0b10001, 0b10001, 0b10010, 0b11100],
        ['E'] = [0b11111, 0b10000, 0b10000, 0b11110, 0b10000, 0b10000, 0b11111],
        ['F'] = [0b11111, 0b10000, 0b10000, 0b11110, 0b10000, 0b10000, 0b10000],
        ['G'] = [0b01110, 0b10001, 0b10000, 0b10111, 0b10001, 0b10001, 0b01110],
        ['H'] = [0b10001, 0b10001, 0b10001, 0b11111, 0b10001, 0b10001, 0b10001],
        ['J'] = [0b00111, 0b00010, 0b00010, 0b00010, 0b10010, 0b10010, 0b01100],
        ['K'] = [0b10001, 0b10010, 0b10100, 0b11000, 0b10100, 0b10010, 0b10001],
        ['L'] = [0b10000, 0b10000, 0b10000, 0b10000, 0b10000, 0b10000, 0b11111],
        ['M'] = [0b10001, 0b11011, 0b10101, 0b10101, 0b10001, 0b10001, 0b10001],
        ['N'] = [0b10001, 0b11001, 0b10101, 0b10011, 0b10001, 0b10001, 0b10001],
        ['P'] = [0b11110, 0b10001, 0b10001, 0b11110, 0b10000, 0b10000, 0b10000],
        ['Q'] = [0b01110, 0b10001, 0b10001, 0b10001, 0b10101, 0b10010, 0b01101],
        ['R'] = [0b11110, 0b10001, 0b10001, 0b11110, 0b10100, 0b10010, 0b10001],
        ['S'] = [0b01111, 0b10000, 0b10000, 0b01110, 0b00001, 0b00001, 0b11110],
        ['T'] = [0b11111, 0b00100, 0b00100, 0b00100, 0b00100, 0b00100, 0b00100],
        ['U'] = [0b10001, 0b10001, 0b10001, 0b10001, 0b10001, 0b10001, 0b01110],
        ['V'] = [0b10001, 0b10001, 0b10001, 0b10001, 0b10001, 0b01010, 0b00100],
        ['W'] = [0b10001, 0b10001, 0b10001, 0b10101, 0b10101, 0b11011, 0b10001],
        ['X'] = [0b10001, 0b10001, 0b01010, 0b00100, 0b01010, 0b10001, 0b10001],
        ['Y'] = [0b10001, 0b10001, 0b01010, 0b00100, 0b00100, 0b00100, 0b00100],
        ['Z'] = [0b11111, 0b00001, 0b00010, 0b00100, 0b01000, 0b10000, 0b11111],
    };

    public static GeneratedCaptcha Generate()
    {
        var chars = new char[CodeLength];
        for (var i = 0; i < CodeLength; i++)
        {
            chars[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
        }

        var code = new string(chars);
        var mask = new bool[Width * Height];

        const int scale = 6;
        for (var i = 0; i < CodeLength; i++)
        {
            if (!Font.TryGetValue(chars[i], out var glyph))
                continue;

            var baseX = 4 + i * 34 + RandomNumberGenerator.GetInt32(-1, 2);
            var baseY = (Height - 7 * scale) / 2 + RandomNumberGenerator.GetInt32(-4, 5);

            for (var row = 0; row < 7; row++)
            {
                var rowBits = glyph[row];
                for (var col = 0; col < 5; col++)
                {
                    if ((rowBits & (1 << (4 - col))) == 0)
                        continue;

                    FillMaskRect(mask, baseX + col * scale, baseY + row * scale, scale, scale);
                }
            }
        }

        var bg = CreateNoiseBuffer();
        var fg = CreateNoiseBuffer();

        var fgDir = RandomNumberGenerator.GetInt32(2) == 0 ? 1 : -1;
        var bgDir = -fgDir;

        var totalBits = Width * Height * FrameCount;
        var packed = new byte[(totalBits + 7) / 8];
        var refreshCount = Width * Height * 6 / 100;

        var bitIndex = 0;
        for (var f = 0; f < FrameCount; f++)
        {
            for (var i = 0; i < mask.Length; i++)
            {
                var bit = mask[i] ? fg[i] : bg[i];
                if (bit)
                    packed[bitIndex >> 3] |= (byte) (1 << (bitIndex & 7));

                bitIndex++;
            }

            ShiftHorizontal(fg, fgDir);
            ShiftHorizontal(bg, bgDir);

            RefreshRandomPixels(fg, refreshCount);
            RefreshRandomPixels(bg, refreshCount);
        }

        return new GeneratedCaptcha(code, Width, Height, FrameCount, Fps, packed);
    }

    private static bool[] CreateNoiseBuffer()
    {
        var raw = new byte[Width * Height];
        RandomNumberGenerator.Fill(raw);

        var buf = new bool[raw.Length];
        for (var i = 0; i < raw.Length; i++)
        {
            buf[i] = raw[i] >= 128;
        }

        return buf;
    }

    private static void ShiftHorizontal(bool[] buf, int dir)
    {
        if (dir > 0)
        {
            for (var y = 0; y < Height; y++)
            {
                var row = y * Width;
                for (var x = Width - 1; x > 0; x--)
                {
                    buf[row + x] = buf[row + x - 1];
                }

                buf[row] = RandomNumberGenerator.GetInt32(2) == 1;
            }
        }
        else
        {
            for (var y = 0; y < Height; y++)
            {
                var row = y * Width;
                for (var x = 0; x < Width - 1; x++)
                {
                    buf[row + x] = buf[row + x + 1];
                }

                buf[row + Width - 1] = RandomNumberGenerator.GetInt32(2) == 1;
            }
        }
    }

    private static void RefreshRandomPixels(bool[] buf, int count)
    {
        for (var i = 0; i < count; i++)
        {
            var idx = RandomNumberGenerator.GetInt32(buf.Length);
            buf[idx] = RandomNumberGenerator.GetInt32(2) == 1;
        }
    }

    private static void FillMaskRect(bool[] mask, int x, int y, int w, int h)
    {
        for (var dy = 0; dy < h; dy++)
        {
            var py = y + dy;
            if (py < 0 || py >= Height)
                continue;

            var rowOffset = py * Width;
            for (var dx = 0; dx < w; dx++)
            {
                var px = x + dx;
                if (px < 0 || px >= Width)
                    continue;

                mask[rowOffset + px] = true;
            }
        }
    }
}
