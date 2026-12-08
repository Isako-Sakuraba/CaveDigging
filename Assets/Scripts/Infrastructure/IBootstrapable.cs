namespace Game.Infrastructure
{
    public interface IBootstrapable
    {
        void Bootstrap();
    }

    public interface IBootstrapService : IBootstrapable
    {
    }
}
