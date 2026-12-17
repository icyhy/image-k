using System;
using System.IO;

namespace ImageK.IO
{
    public class RandomAccessFile : IDisposable
    {
        private Stream _stream;
        private readonly bool _ownsStream;

        public RandomAccessFile()
        {
        }

        public RandomAccessFile(string path, string mode)
        {
            bool rw = !string.IsNullOrEmpty(mode) && mode.IndexOf('w', StringComparison.OrdinalIgnoreCase) >= 0;
            _stream = rw
                ? new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.ReadWrite)
                : new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            _ownsStream = true;
        }

        public RandomAccessFile(System.IO.FileInfo file, string mode)
            : this(file?.FullName ?? throw new ArgumentNullException(nameof(file)), mode)
        {
        }

        public RandomAccessFile(Stream stream)
        {
            _stream = stream ?? throw new ArgumentNullException(nameof(stream));
            _ownsStream = false;
        }

        public void Close()
        {
            if (_stream != null && _ownsStream)
            {
                _stream.Dispose();
                _stream = null;
            }
        }

        public void Dispose()
        {
            Close();
        }

        public void seek(long loc)
        {
            if (_stream == null) throw new InvalidOperationException("RandomAccessFile stream is closed.");
            _stream.Seek(loc, SeekOrigin.Begin);
        }

        public long getFilePointer()
        {
            if (_stream == null) throw new InvalidOperationException("RandomAccessFile stream is closed.");
            return _stream.Position;
        }

        public long length()
        {
            if (_stream == null) throw new InvalidOperationException("RandomAccessFile stream is closed.");
            return _stream.Length;
        }

        public int read(byte[] bytes, int off, int len)
        {
            if (_stream == null) throw new InvalidOperationException("RandomAccessFile stream is closed.");
            if (bytes == null) throw new ArgumentNullException(nameof(bytes));
            if (len == 0) return 0;
            int n = _stream.Read(bytes, off, len);
            return n == 0 ? -1 : n;
        }
    }
}
