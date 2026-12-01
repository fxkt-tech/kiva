namespace Kiva.Core
{
    public interface IScreen
    {
        bool IsOpen { get; }
        void Back();
    }
}
