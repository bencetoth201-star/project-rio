using UnityEngine;

namespace Rio.Kampf
{
    /// <summary>
    /// Leichte Zeitlupe beim letzten Kill: hat der Spieler jemanden
    /// getoetet und lebt im Umkreis (RioGefuehlWerte.letzterKillUmkreis)
    /// sonst niemand mehr, den die Zielhilfe meinen wuerde - Gegner,
    /// Dummys, keine Zielscheiben -, laeuft die Zeit kurz langsamer.
    ///
    /// Nicht, solange die Kugel-Kamera fliegt; die hat ihre eigene.
    /// Abschaltbar in RioGefuehlWerte.
    /// </summary>
    public static class RioLetzterKill
    {
        /// <summary>Wann zuletzt ausgeloest (zum Ansehen).</summary>
        public static float Zuletzt { get; private set; } = -99f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Anmelden()
        {
            Zuletzt = -99f;
            RioKampfRegeln.Getroffen -= Getroffen;
            RioKampfRegeln.Getroffen += Getroffen;
        }

        static void Getroffen(RioTreffer t, bool toedlich)
        {
            if (!toedlich) return;
            var w = RioGefuehlWerte.Da;
            if (!w.letzterKillZeitlupe || RioKugelKamera.Aktiv) return;
            var st = RioKampfStatus.Spieler;
            if (st == null || st.Wurzel == null || t.quelle == null || t.quelle.transform != st.Wurzel) return;

            float r2 = w.letzterKillUmkreis * w.letzterKillUmkreis;
            var alle = RioLeben.Alle;
            for (int i = 0; i < alle.Count; i++)
            {
                var l = alle[i];
                if (l == null || !l.Lebt || !l.zielhilfe) continue;
                if (l.transform.IsChildOf(st.Wurzel)) continue;
                if ((l.transform.position - t.punkt).sqrMagnitude <= r2) return;   // noch jemand da
            }
            Zuletzt = Time.unscaledTime;
            RioZeitlupe.Ausloesen(w.letzterKillFaktor, w.letzterKillDauer, 0.35f);
        }
    }
}
