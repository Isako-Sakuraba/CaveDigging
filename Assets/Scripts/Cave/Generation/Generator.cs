using System;

namespace Game.Cave
{
    [Serializable]
    public abstract class Generator
    {
        /// <summary>Runs this generation step with a new random source.</summary>
        public void Generate(CavePoint[,] points)
        {
            Generate(points, new Random());
        }

        /// <summary>Applies this generation step to the cave grid.</summary>
        public abstract void Generate(CavePoint[,] points, Random random);
    }
}
