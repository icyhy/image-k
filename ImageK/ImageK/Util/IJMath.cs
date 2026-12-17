using System;

namespace ImageK.Util
{
    public static class IJMath
    {
        private const double A = 0.05857895078654250866288;
        private const double B = -0.00626245895772819579;
        private const double C = -0.00299946450696036814;
        private const double D = 0.289389696496082416;
        private const double E = 0.0539962589851632982;
        private const double F = 0.00508516909930653109;
        private const double G = 0.000215969713046142876;
        private const double H = -0.000225663858340491571;
        private const double I = -3.06833213472529049e-7;

        /* This approximation of the error function erf has maximum absolute and relative errors below 1e-12. */
        public static double erf(double x)
        {
            if (double.IsNaN(x))
                return double.NaN;
            double x2 = sqr(x);
            if (x2 < 1e-8)
                return (2.0 / Math.Sqrt(Math.PI)) * x * (1.0 + x2 * (-1.0 / 3.0 + x2 * (1.0 / 10.0)));
            double val = x2 > 36.0 ? 1.0 :
                Math.Sqrt(1.0 - Math.Exp(-sqr(x * ((2.0 / Math.Sqrt(Math.PI) - A) + A *
                (1.0 + x2 * x2 * (B + x2 * (C + x2 * (H + x2 * I)))) /
                (1.0 + x2 * (D + x2 * (E + x2 * (F + x2 * G))))))));
            return x > 0 ? val : -val;
        }

        private static double sqr(double x) => x * x;
    }
}
