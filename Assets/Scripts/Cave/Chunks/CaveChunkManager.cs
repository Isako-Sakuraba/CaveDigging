using System;

namespace Game.Cave
{
    public sealed class CaveChunkManager
    {
        private CaveChunk[,] _chunks;

        public int ChunkSize { get; }
        public int ChunkColumns => _chunks?.GetLength(0) ?? 0;
        public int ChunkRows => _chunks?.GetLength(1) ?? 0;
        public int SourceWidth { get; private set; }
        public int SourceHeight { get; private set; }
        public int Width => ChunkColumns * ChunkSize;
        public int Height => ChunkRows * ChunkSize;

        /// <summary>Reports the owning chunk after a point changes.</summary>
        public event Action<CaveChunk> ChunkChanged;
        public event Action<CaveChunk> ChunkCreated;

        /// <summary>Reports global x and y, followed by the old and new point values.</summary>
        public event Action<int, int, CavePoint, CavePoint> PointChanged;

        public CaveChunkManager(CavePoint[,] points, int chunkSize = 16) : this(chunkSize)
        {
            Initialize(points);
        }

        public CaveChunkManager(int chunkSize = 16)
        {
            if (chunkSize < 2 || (chunkSize & (chunkSize - 1)) != 0)
                throw new ArgumentOutOfRangeException(nameof(chunkSize), "Chunk size must be a power of two of at least 2.");

            ChunkSize = chunkSize;
        }

        public void Initialize(CavePoint[,] points)
        {
            if (points == null)
                throw new ArgumentNullException(nameof(points));
            if (_chunks != null)
                throw new InvalidOperationException("The cave chunks have already been initialized.");

            SourceWidth = points.GetLength(0);
            SourceHeight = points.GetLength(1);
            _chunks = new CaveChunk[CountChunks(SourceWidth), CountChunks(SourceHeight)];

            for (int y = 0; y < ChunkRows; y++)
            for (int x = 0; x < ChunkColumns; x++)
                _chunks[x, y] = new CaveChunk(this, x, y);

            // The unused part of each edge chunk keeps its default density of zero.
            for (int y = 0; y < SourceHeight; y++)
            for (int x = 0; x < SourceWidth; x++)
                GetChunk(x / ChunkSize, y / ChunkSize).SetLocalPoint(x % ChunkSize, y % ChunkSize, points[x, y]);

            for (int y = 0; y < ChunkRows; y++)
            for (int x = 0; x < ChunkColumns; x++)
                ChunkCreated?.Invoke(GetChunk(x, y));
        }

        public CavePoint this[int x, int y]
        {
            get => _chunks[x / ChunkSize, y / ChunkSize].GetLocalPoint(x % ChunkSize, y % ChunkSize);
            set
            {
                CaveChunk chunk = _chunks[x / ChunkSize, y / ChunkSize];
                int localX = x % ChunkSize;
                int localY = y % ChunkSize;
                CavePoint previous = chunk.GetLocalPoint(localX, localY);
                if (previous.Material == CaveMaterial.Bedrock ||
                    (previous.Material == value.Material && previous.Density.Equals(value.Density)))
                    return;

                chunk.SetLocalPoint(localX, localY, value);
                PointChanged?.Invoke(x, y, previous, value);
                ChunkChanged?.Invoke(chunk);
                chunk.NotifyChanged(localX, localY, previous, value);
            }
        }

        public CaveChunk GetChunk(int column, int row) => _chunks[column, row];

        private int CountChunks(int length)
        {
            int count = length / ChunkSize;
            if (length % ChunkSize != 0)
                count++;

            return count;
        }
    }
}
