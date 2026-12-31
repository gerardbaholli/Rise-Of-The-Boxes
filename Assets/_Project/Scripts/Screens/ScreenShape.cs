namespace RiseOfTheBoxes.Monolith
{
    /// <summary>How the interface is laid out. It depends on the shape of the screen and not on the platform.</summary>
    public enum ScreenShape
    {
        /// <summary>Monitor, television, tablet on its side: text at the sides of the tower.</summary>
        Wide,

        /// <summary>Phone and tablet held upright: text above and below the tower.</summary>
        Tall,

        /// <summary>Phone on its side: like Wide, with little height.</summary>
        Low
    }

    public enum DeviceKind
    {
        Desktop,
        Handheld,
        Console
    }
}
