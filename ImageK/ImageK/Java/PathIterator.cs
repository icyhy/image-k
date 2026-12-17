namespace ImageK.Java
{
    public interface PathIterator
    {
        public const int WIND_EVEN_ODD = 0;
        public const int WIND_NON_ZERO = 1;
        public const int SEG_MOVETO = 0;
        public const int SEG_LINETO = 1;
        public const int SEG_QUADTO = 2;
        public const int SEG_CUBICTO = 3;
        public const int SEG_CLOSE = 4;

        bool isDone();
        void next();
        int currentSegment(float[] coords);
    }
}
