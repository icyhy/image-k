using System;
using System.IO;
using System.IO.Compression;

namespace ImageK.Java
{
    /// <summary>
    /// Managed GZIP decompression adapter over <see cref="InputStream"/>.
    /// </summary>
    public class GZIPInputStream : InputStream
    {
        private readonly GZipStream gzipStream;
        private readonly InputStream inner;

        public GZIPInputStream(InputStream rs) : this(rs, 8192)
        {
        }

        public GZIPInputStream(InputStream rs, int bufferSize)
        {
            inner = rs ?? throw new ArgumentNullException(nameof(rs));
            gzipStream = new GZipStream(new InputStreamAdapter(rs), CompressionMode.Decompress, leaveOpen: false);
        }

        public long skip(long skipCount)
        {
            if (skipCount <= 0)
                return 0;

            byte[] scratch = new byte[Math.Min(4096, (int)Math.Min(skipCount, 4096L))];
            long remaining = skipCount;
            long skipped = 0;
            while (remaining > 0)
            {
                int toRead = (int)Math.Min(scratch.Length, remaining);
                int read = gzipStream.Read(scratch, 0, toRead);
                if (read <= 0)
                    break;
                remaining -= read;
                skipped += read;
            }
            return skipped;
        }

        public int Read(byte[] bytes, int off, int len)
        {
            if (len == 0)
                return 0;
            int count = gzipStream.Read(bytes, off, len);
            return count == 0 ? -1 : count;
        }

        public void Close()
        {
            gzipStream.Dispose();
            inner.Close();
        }

        private sealed class InputStreamAdapter : Stream
        {
            private readonly InputStream source;

            public InputStreamAdapter(InputStream source)
            {
                this.source = source;
            }

            public override bool CanRead => true;
            public override bool CanSeek => false;
            public override bool CanWrite => false;
            public override long Length => throw new NotSupportedException();
            public override long Position
            {
                get => throw new NotSupportedException();
                set => throw new NotSupportedException();
            }

            public override void Flush()
            {
            }

            public override int Read(byte[] buffer, int offset, int count)
            {
                int n = source.Read(buffer, offset, count);
                return n < 0 ? 0 : n;
            }

            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();
            public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                    source.Close();
                base.Dispose(disposing);
            }
        }
    }
}
