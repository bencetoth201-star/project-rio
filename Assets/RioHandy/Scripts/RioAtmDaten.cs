using UnityEngine;

namespace Rio.Handy
{
    [CreateAssetMenu(menuName = "Rio/Banco/ATM")]
    public sealed class RioAtmDaten : ScriptableObject
    {
        public int[] schnell = { 100, 500, 1000, 5000 };
        [Min(0)] public int tageslimit = 10000;
        [Tooltip("Only for withdrawals outside Banco"), Min(0)] public int gebuehr;
        [Min(.01f)] public float zaehlen = 1, warten = 10, schieben = .35f,
            greifen = .38f, fahrt = .35f, blende = .15f;
        [Min(.1f)] public float radius = 1.8f;
    }
}
