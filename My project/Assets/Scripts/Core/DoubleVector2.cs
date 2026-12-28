using System;

namespace RocketSim.Core
{
    public readonly struct DoubleVector2
    {
        public static readonly DoubleVector2 Zero = new DoubleVector2(0.0, 0.0);

        public double X { get; }
        public double Y { get; }

        public DoubleVector2(double x, double y)
        {
            X = x;
            Y = y;
        }

        public double Magnitude => Math.Sqrt(X * X + Y * Y);

        public static DoubleVector2 operator +(DoubleVector2 left, DoubleVector2 right) =>
            new DoubleVector2(left.X + right.X, left.Y + right.Y);

        public static DoubleVector2 operator -(DoubleVector2 left, DoubleVector2 right) =>
            new DoubleVector2(left.X - right.X, left.Y - right.Y);

        public static DoubleVector2 operator *(DoubleVector2 vector, double scalar) =>
            new DoubleVector2(vector.X * scalar, vector.Y * scalar);

        public static DoubleVector2 operator /(DoubleVector2 vector, double scalar) =>
            new DoubleVector2(vector.X / scalar, vector.Y / scalar);
    }
}
