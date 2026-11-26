namespace DigitalLogistics.Item.Controller
{
    internal interface Controllable<out T> where T : Controller<GameItem>
    {
        T Controller { get; }
    }

    internal interface Controller<out T> where T : GameItem
    {
        T Item { get; }
    }
}
