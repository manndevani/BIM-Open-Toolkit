using System;

namespace BimOpenToolkit.Core
{
    public static class Geo
    {
        /// <summary>Moves a WGS84 position by metres east and north (True North). Good to
        /// centimetres over a few kilometres.</summary>
        public static (double Latitude, double Longitude) Offset(double latitude, double longitude, double eastMetres, double northMetres)
        {
            const double a = 6378137.0, e2 = 0.00669437999014;
            var phi = latitude * Math.PI / 180;
            var w = 1 - e2 * Math.Sin(phi) * Math.Sin(phi);
            var meridian = a * (1 - e2) / Math.Pow(w, 1.5);
            var normal = a / Math.Sqrt(w);
            return (latitude + northMetres / meridian * 180 / Math.PI,
                    longitude + eastMetres / (normal * Math.Cos(phi)) * 180 / Math.PI);
        }
    }
}
