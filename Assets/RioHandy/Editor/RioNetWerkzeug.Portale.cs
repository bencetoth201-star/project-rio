using Rio.Inventar;
using UnityEditor;
using UnityEngine;

namespace Rio.Handy.EditorTools
{
    /// <summary>
    /// Test-Menues fuer Krypto und Geld (nur im Play Mode): Woche weiter,
    /// Ereignisse ausloesen, Bargeld dazu. Aendert nur Testwerte des Spielstands.
    /// </summary>
    public static partial class RioNetWerkzeug
    {
        const string TestMenue = "Tools/Rio/Handy/Krypto testen/";

        static bool ImSpiel()
        {
            if (Application.isPlaying) return true;
            Debug.Log("[Rio] Nur im Play Mode verfügbar.");
            return false;
        }

        static void Ereignis(RioGeld.Story art)
        {
            if (!ImSpiel()) return;
            Debug.Log("[Rio] " + art + (RioGeld.Ereignis(art) ? " ausgelöst: " + RioGeld.Nachricht : " ging nicht."));
        }

        [MenuItem(TestMenue + "Woche weiter")]
        static void WocheWeiter()
        {
            if (!ImSpiel()) return;
            RioGeld.WocheWeiter();
            Debug.Log("[Rio] Woche " + (RioGeld.Woche + 1) + ": " + RioGeld.Nachricht);
        }

        [MenuItem(TestMenue + "Pump")] static void Pump() => Ereignis(RioGeld.Story.Pump);
        [MenuItem(TestMenue + "Crash")] static void Crash() => Ereignis(RioGeld.Story.Crash);
        [MenuItem(TestMenue + "Rugpull")] static void Rugpull() => Ereignis(RioGeld.Story.Rugpull);
        [MenuItem(TestMenue + "YOU ARE FUCKED WEEKEND")] static void Yafw() => Ereignis(RioGeld.Story.YAFW);
        [MenuItem(TestMenue + "Eingang (Kontakt schickt Coins)")] static void Post() => Ereignis(RioGeld.Story.Post);

        [MenuItem(TestMenue + "+ R$ 500 Bargeld")]
        static void Bargeld()
        {
            if (!ImSpiel()) return;
            RioInventar.BargeldDazu(500);
            Debug.Log("[Rio] Bargeld jetzt " + RioGeld.Real((long)RioInventar.Bargeld));
        }
    }
}
