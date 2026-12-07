using UnityEngine;

namespace Rio.Handy
{
    /// <summary>
    /// Die Farben des Handys. Dieselben Rio-Farben wie im Kampf-HUD
    /// (Dunkelgruen, Waldgruen, Erdbraun, Sand), dazu ein helleres Gruen
    /// fuer Akzente und ein fast schwarzes Braun fuer das Gehaeuse.
    /// </summary>
    public static class RioHandyFarben
    {
        public static readonly Color Nachtgruen = Hex(0x13261C);
        public static readonly Color Dunkelgruen = Hex(0x1F3A2B);
        public static readonly Color Waldgruen = Hex(0x2E5E3E);
        public static readonly Color Blattgruen = Hex(0x5E9C62);
        public static readonly Color Erdbraun = Hex(0x5A3E2B);
        public static readonly Color Holz = Hex(0x8A6242);
        public static readonly Color Sand = Hex(0xD8C3A0);
        public static readonly Color SandHell = Hex(0xF4EAD6);
        public static readonly Color Gehaeuse = Hex(0x211812);
        public static readonly Color Rot = Hex(0xB4543A);

        public static Color Hex(int rgb, float a = 1f) =>
            new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, a);

        public static Color A(Color c, float a)
        {
            c.a = a;
            return c;
        }
    }
}
