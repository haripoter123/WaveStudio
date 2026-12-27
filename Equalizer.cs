using System;
using System.Linq;

namespace WaveStudio
{
    // Squared magnitude of an RBJ peaking filter at 48 kHz, evaluated on the unit circle.
    internal struct FilterBand
    {
        readonly double centre, upper, lower;
        internal FilterBand(double gain, double hz, double q)
        {
            double phase = hz * Math.PI / 24000.0;
            centre = Math.Cos(phase);
            double alpha = Math.Sin(phase) / (2 * q);
            double ratio = Math.Pow(10.0, gain / 20.0);
            upper = alpha * alpha * ratio;
            lower = alpha * alpha / ratio;
        }
        internal double Power(double cos, double sinSquared)
        {
            double delta = (cos - centre) * (cos - centre);
            return (delta + upper * sinSquared) / (delta + lower * sinSquared);
        }
        internal static FilterBand[] FactoryFromPayload(byte[] p)
        {
            if (p == null || p.Length != 116 || p[15] == 0 || p[15] > 10) return null;
            var filters = new FilterBand[p[15]];
            for (int i = 0; i != filters.Length; ++i)
            {
                int offset = 16 + i * 10;
                double gain = BitConverter.ToSingle(p, offset + 1), hz = BitConverter.ToSingle(p, offset + 5);
                double q = p[offset + 9] / 8.0;
                if (p[offset] != 1 || !(gain >= -32 && gain <= 32 && hz >= 10 && hz <= 22000 && q > 0))
                    return null;
                filters[i] = new FilterBand(gain, hz, q);
            }
            return filters;
        }
    }

    internal sealed class EqCurve
    {
        internal static readonly int[] Frequencies = {32,64,125,250,500,1000,2000,4000,8000,16000};
        internal const byte User = 0xE6;
        internal readonly byte Category;
        internal readonly float[] Gains;
        internal readonly string Title;
        internal readonly float Pregain, Calibration;
        internal static readonly EqCurve[] Presets = {
            new EqCurve(0, "Выкл.", new float[10], 0, 0),
            new EqCurve(1, "Jazz", new float[]{4,3,1,2.5f,-1.5f,-1.5f,0,1,3,4}, -4, 4.935f),
            new EqCurve(2, "Vocal", new float[]{-1.5f,-3,-3,1,3.5f,3.5f,3,1.5f,0,-1.5f}, -3.5f, 3.132f),
            new EqCurve(3, "Bass", new float[]{3,3,2,0,0,0,0,0,0,0}, -3, 3.996f),
            new EqCurve(9, "Extreme Bass", new float[]{4,3,5,3.5f,-1,0,0,2,2,0}, -8, 5.201f)
        };

        EqCurve(byte category, string title, float[] gains, float pregain, float calibration)
        {
            if (!Valid(gains)) throw new ArgumentOutOfRangeException("gains");
            Category = category; Title = title; Gains = (float[])gains.Clone();
            Pregain = pregain; Calibration = calibration;
        }

        internal static bool Valid(float[] gains)
        {
            return gains != null && gains.Length == 10 && gains.All(g => g >= -8 && g <= 8);
        }
        internal static EqCurve Custom(float[] gains, string name = "Свой профиль")
        {
            return new EqCurve(User, name, gains, 0, 0);
        }

        internal bool SameAs(EqCurve other)
        {
            if (other == null || other.Category != Category) return false;
            for (int i = 0; i < 10; i++)
                if (Math.Abs(Gains[i] - other.Gains[i]) > 0.02) return false;
            return true;
        }

        internal static EqCurve FromPayload(byte[] p)
        {
            if (p == null || p.Length != 116 || p[15] != 10) return null;
            var g = new float[10];
            for (int i = 0; i < 10; i++)
            {
                int off = 16 + 10 * i;
                g[i] = BitConverter.ToSingle(p, off + 1);
                if (p[off] != 1 || BitConverter.ToSingle(p, off + 5) != Frequencies[i]) return null;
            }
            if (!Valid(g)) return null;
            var preset = Presets.FirstOrDefault(t => t.Category == p[1]);
            if (preset != null && g.SequenceEqual(preset.Gains)) return preset;
            return Custom(g);
        }

        internal static float Calibrate(float[] gains, FilterBand[] factory)
        {
            if (!Valid(gains)) throw new ArgumentException("Значение выходит за диапазон эквалайзера.");
            if (gains.All(g => g == 0)) return 0;
            if (factory == null || factory.Length == 0)
                throw new InvalidOperationException("Не получена заводская кривая. Обновите данные наушников.");
            var filters = factory.Concat(gains.Select((gain, i) => new FilterBand(gain, Frequencies[i], 1))).ToArray();
            double peak = 0;
            for (int i = 0; i <= 4096; i++)
            {
                double phase = Math.PI / 1200 * Math.Exp(i * Math.Log(1000.0) / 4096);
                double cos = Math.Cos(phase), sinSquared = 1 - cos * cos, v = 1;
                foreach (var f in filters) v *= f.Power(cos, sinSquared);
                peak = Math.Max(peak, v);
            }
            double result = Math.Max(0, 10 * Math.Log10(peak) + 0.406);
            if (!(result >= 0 && result < 32)) throw new InvalidOperationException("Проверьте уровни эквалайзера.");
            return (float)result;
        }

        static void FloatAt(byte[] bytes, int offset, float value)
        {
            Buffer.BlockCopy(BitConverter.GetBytes(value), 0, bytes, offset, 4);
        }

        internal byte[] Command(FilterBand[] factory)
        {
            if (!Valid(Gains)) throw new ArgumentOutOfRangeException("Gains");
            byte[] data = new byte[116];
            data[1] = Category;
            FloatAt(data, 2, Category == User ? Calibrate(Gains, factory) : Calibration);
            data[6] = 0x30;
            FloatAt(data, 7, Pregain); FloatAt(data, 11, Pregain);
            data[15] = 10;
            for (int i = 0; i < 10; i++)
            {
                int off = 16 + 10 * i;
                data[off] = 1;
                FloatAt(data, off + 1, Gains[i]);
                FloatAt(data, off + 5, Frequencies[i]);
                data[off + 9] = 1;
            }
            return Frame.Make(0xA2, data);
        }
    }
}

