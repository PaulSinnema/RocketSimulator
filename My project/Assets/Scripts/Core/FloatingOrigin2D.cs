namespace RocketSim.Core
{
    public sealed class FloatingOrigin2D
    {
        public DoubleVector2 OriginMeters { get; private set; } = DoubleVector2.Zero;

        public void SetOrigin(DoubleVector2 originMeters)
        {
            OriginMeters = originMeters;
        }

        public DoubleVector2 ToRelativePosition(DoubleVector2 worldPositionMeters)
        {
            return worldPositionMeters - OriginMeters;
        }
    }
}
