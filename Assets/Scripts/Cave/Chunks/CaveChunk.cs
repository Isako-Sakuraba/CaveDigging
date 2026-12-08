using System;

namespace Game.Cave
{
    public sealed class CaveChunk
    {
        private readonly CaveChunkManager _manager;
        private readonly CavePoint[,] _points;

        public int Column { get; }
        public int Row { get; }
        public int Size => _manager.ChunkSize;
        public int OriginX => Column * Size;
        public int OriginY => Row * Size;

        public event Action Changed;

        /// <summary>Reports local x and y, followed by the old and new point values.</summary>
        public event Action<int, int, CavePoint, CavePoint> PointChanged;

        internal CaveChunk(CaveChunkManager manager, int column, int row)
        {
            _manager = manager;
            Column = column;
            Row = row;
            _points = new CavePoint[Size, Size];
        }

        /// <summary>Uses coordinates relative to this chunk's origin, including neighboring chunks.</summary>
        public CavePoint this[int x, int y]
        {
            get => _manager[OriginX + x, OriginY + y];
            set => _manager[OriginX + x, OriginY + y] = value;
        }

        internal CavePoint GetLocalPoint(int x, int y) => _points[x, y];

        internal void SetLocalPoint(int x, int y, CavePoint point) => _points[x, y] = point;

        internal void NotifyChanged(int x, int y, CavePoint oldPoint, CavePoint newPoint)
        {
            PointChanged?.Invoke(x, y, oldPoint, newPoint);
            Changed?.Invoke();
        }
    }
}
