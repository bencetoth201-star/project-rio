using System;
using System.Collections;
using System.Globalization;
using Rio.Inventar;
using Rio.Kampf;
using UnityEngine;

namespace Rio.Handy
{
    /// <summary>
    /// Die Faehigkeiten der Kontakte (<see cref="RioFaehigkeit"/>):
    /// pruefen, bezahlen, Abklingzeit, Wirkung. Die Kontakte-App fragt
    /// <see cref="Pruefen"/> und ruft <see cref="Nutzen"/>.
    ///
    /// Wirkung je Art:
    /// - Hacker: <see cref="RioSicherheit.Abschalten"/> (PLATZHALTER, es gibt
    ///   noch keine Kameras; Heists und Kameras fragen dort ab).
    /// - Fahrer: Ereignis <see cref="FluchtwagenAngefordert"/> (PLATZHALTER fuer
    ///   das Fahrzeug-System). Bis dahin: nach der Wartezeit steht das Modell
    ///   aus der Faehigkeit neben dem Ort (nicht fahrbar) und ein Marker auf
    ///   der Karte.
    /// - Arzt: Leben der Figur voll (echt).
    /// - Anwalt: <see cref="RioFahndung.Senken"/> um einen Stern (PLATZHALTER,
    ///   es gibt noch keine Polizei).
    ///
    /// Abklingzeiten laufen in echter Zeit und stehen in PlayerPrefs.
    /// </summary>
    public static class RioKontaktDienste
    {
        const string Vorsilbe = "Rio.Faehigkeit.";
        public const string FluchtwagenMarker = "Fluchtwagen";

        /// <summary>Eine Faehigkeit wurde genutzt (bezahlt, Wirkung laeuft).</summary>
        public static event Action<RioKontakt, RioFaehigkeit> Genutzt;

        /// <summary>
        /// PLATZHALTER-Haken fuer das Fahrzeug-System: ein Fluchtwagen soll zu
        /// diesem Ort kommen (Ort, Wartezeit in Sekunden). Wer zuhoert und den
        /// Wagen selbst bringt, setzt <see cref="FluchtwagenUebernommen"/> auf
        /// true - dann stellt der Platzhalter kein Modell hin.
        /// </summary>
        public static event Action<Vector3, float> FluchtwagenAngefordert;

        /// <summary>Hat ein echtes Fahrzeug-System den Fluchtwagen uebernommen?</summary>
        public static bool FluchtwagenUebernommen;

        static Laeufer _laeufer;
        static GameObject _wagen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen()
        {
            Genutzt = null;
            FluchtwagenAngefordert = null;
            FluchtwagenUebernommen = false;
            _laeufer = null;
            _wagen = null;
        }

        // ------------------------------------------------ Abklingzeit

        /// <summary>Sekunden, bis der Kontakt wieder kann (0: jetzt).</summary>
        public static float Rest(RioKontakt k)
        {
            if (k == null) return 0f;
            string s = PlayerPrefs.GetString(Vorsilbe + k.name, "");
            if (string.IsNullOrEmpty(s) || !long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out long bis)) return 0f;
            double rest = (bis - DateTime.UtcNow.Ticks) / (double)TimeSpan.TicksPerSecond;
            return rest > 0 ? (float)rest : 0f;
        }

        static void Warten(RioKontakt k, float sekunden)
        {
            long bis = DateTime.UtcNow.Ticks + (long)(sekunden * TimeSpan.TicksPerSecond);
            PlayerPrefs.SetString(Vorsilbe + k.name, bis.ToString(CultureInfo.InvariantCulture));
            PlayerPrefs.Save();
        }

        /// <summary>"4:05" bzw. "1:02:00".</summary>
        public static string Dauer(float sekunden)
        {
            int s = Mathf.CeilToInt(sekunden);
            if (s >= 3600) return (s / 3600) + ":" + (s / 60 % 60).ToString("00") + ":" + (s % 60).ToString("00");
            return (s / 60) + ":" + (s % 60).ToString("00");
        }

        // ------------------------------------------------ Pruefen und Nutzen

        public enum Zustand { Bereit, KeineFaehigkeit, Rang, Wartet, ZuWenigGeld, Unnoetig }

        /// <summary>Kann der Spieler die Faehigkeit gerade nutzen? Sonst Grund als Text.</summary>
        public static Zustand Pruefen(RioKontakt k, out string grund)
        {
            grund = null;
            var f = k != null ? k.faehigkeit : null;
            if (f == null)
            {
                grund = "No service.";
                return Zustand.KeineFaehigkeit;
            }
            if (f.rangNoetig > RioRang.Stufe)
            {
                grund = "Only from rank " + RioRang.Namen[Mathf.Clamp(f.rangNoetig, 0, RioRang.Namen.Length - 1)] + ".";
                return Zustand.Rang;
            }
            float rest = Rest(k);
            if (rest > 0f)
            {
                grund = k.anzeigeName + " is available again in " + Dauer(rest) + ".";
                return Zustand.Wartet;
            }
            switch (f.art)
            {
                case RioFaehigkeitArt.Anwalt:
                    if (RioFahndung.Sterne <= 0)
                    {
                        grund = "Nobody is looking for you - the lawyer has nothing to do.";
                        return Zustand.Unnoetig;
                    }
                    break;
                case RioFaehigkeitArt.Arzt:
                    var leben = Leben();
                    if (leben != null && leben.Lebt && leben.Anteil >= 0.999f)
                    {
                        grund = "You are healthy - no doctor needed.";
                        return Zustand.Unnoetig;
                    }
                    break;
                case RioFaehigkeitArt.Hacker:
                    if (RioSicherheit.Aus)
                    {
                        grund = "Cameras and alarms are already off.";
                        return Zustand.Unnoetig;
                    }
                    break;
            }
            if (RioGeld.Kontostand < f.preis)
            {
                grund = "Not enough in your account: " + RioGeld.Text(f.preis - RioGeld.Kontostand) + " missing.";
                return Zustand.ZuWenigGeld;
            }
            return Zustand.Bereit;
        }

        /// <summary>Bezahlen und wirken lassen. Gibt die Meldung fuer den Spieler zurueck (null: ging nicht, grund).</summary>
        public static bool Nutzen(RioKontakt k, out string meldung)
        {
            if (Pruefen(k, out meldung) != Zustand.Bereit) return false;
            var f = k.faehigkeit;
            if (!RioGeld.Bezahlen(f.preis, k.anzeigeName + ": " + f.titel))
            {
                meldung = "Payment declined.";
                return false;
            }
            Warten(k, f.abklingzeit);
            meldung = Wirken(k, f);
            Genutzt?.Invoke(k, f);
            return true;
        }

        static string Wirken(RioKontakt k, RioFaehigkeit f)
        {
            switch (f.art)
            {
                case RioFaehigkeitArt.Hacker:
                    RioSicherheit.Abschalten(f.dauer);
                    Da.Begleiten();
                    return "Cameras and alarms off for " + Dauer(f.dauer) + ".";

                case RioFaehigkeitArt.Arzt:
                    var leben = Leben();
                    if (leben != null && leben.Lebt) leben.Heilen();
                    return k.anzeigeName + " patched you up: full health.";

                case RioFaehigkeitArt.Anwalt:
                    RioFahndung.Senken(1);
                    return "Wanted level lowered: " + RioFahndung.Text(RioFahndung.Sterne);

                default:
                    var figur = RioShopWelt.Figur();
                    var ort = figur != null ? figur.position : Vector3.zero;
                    FluchtwagenUebernommen = false;
                    FluchtwagenAngefordert?.Invoke(ort, f.dauer);
                    if (!FluchtwagenUebernommen) Da.Fluchtwagen(k, f, figur);
                    return k.anzeigeName + " is on the way: getaway car in " + Dauer(f.dauer) + ".";
            }
        }

        static RioLeben Leben()
        {
            var figur = RioShopWelt.Figur();
            if (figur == null) return null;
            var l = figur.GetComponentInParent<RioLeben>();
            return l != null ? l : figur.GetComponentInChildren<RioLeben>();
        }

        // ------------------------------------------------ Laeufer (Wartezeiten)

        static Laeufer Da
        {
            get
            {
                if (_laeufer != null) return _laeufer;
                var go = new GameObject("RioKontaktDienste");
                UnityEngine.Object.DontDestroyOnLoad(go);
                return _laeufer = go.AddComponent<Laeufer>();
            }
        }

        class Laeufer : MonoBehaviour
        {
            bool _hacker;

            public void Begleiten()
            {
                if (_hacker) return;
                _hacker = true;
                StartCoroutine(Hacker());
            }

            IEnumerator Hacker()
            {
                while (RioSicherheit.Aus)
                {
                    RioSicherheit.Pruefen();
                    yield return null;
                }
                RioSicherheit.Pruefen();
                RioInventar.Melden("Cameras and alarms are back on");
                _hacker = false;
            }

            public void Fluchtwagen(RioKontakt k, RioFaehigkeit f, Transform figur)
            {
                StopAllCoroutines();
                _hacker = false;
                if (RioSicherheit.Aus) Begleiten();
                StartCoroutine(Bringen(k, f, figur));
            }

            IEnumerator Bringen(RioKontakt k, RioFaehigkeit f, Transform figur)
            {
                if (_wagen != null) Destroy(_wagen);
                RioKartenMarker.Loeschen(FluchtwagenMarker);
                float bis = Time.time + Mathf.Max(0f, f.dauer);
                while (Time.time < bis) yield return null;

                // Neben die Figur (wo sie jetzt steht): rechts, links oder hinten - wo frei ist - auf den Boden
                var ort = figur != null ? figur.position : Vector3.zero;
                var vorne = figur != null ? Vector3.ProjectOnPlane(figur.forward, Vector3.up).normalized : Vector3.forward;
                if (vorne.sqrMagnitude < 0.01f) vorne = Vector3.forward;
                var rechts = Vector3.Cross(Vector3.up, vorne);
                var ziel = ort + rechts * 4.5f;
                foreach (var seite in new[] { rechts, -rechts, -vorne, vorne })
                {
                    if (Physics.SphereCast(ort + Vector3.up, 1f, seite, out _, 5.5f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    ziel = ort + seite * 4.5f;
                    break;
                }
                if (Physics.Raycast(ziel + Vector3.up * 2f, Vector3.down, out var treffer, 8f, ~0, QueryTriggerInteraction.Ignore))
                    ziel = treffer.point;
                if (f.fahrzeug != null)
                {
                    _wagen = Instantiate(f.fahrzeug, ziel, Quaternion.LookRotation(vorne, Vector3.up));
                    _wagen.name = "Fluchtwagen (Platzhalter, nicht fahrbar)";
                    // Manche importierten Modelle haben leere Bounds (werden sonst weggeschnitten)
                    foreach (var r in _wagen.GetComponentsInChildren<Renderer>())
                        if (r.bounds.size.sqrMagnitude < 1e-6f) r.localBounds = new Bounds(Vector3.zero, Vector3.one * 6f);
                }
                RioKartenMarker.Setzen(FluchtwagenMarker, ziel, RioMarkerArt.Lieferung, "Getaway car");
                RioInventar.Melden("Getaway car from " + k.anzeigeName + " is ready");

                // Nach fuenf Minuten wieder weg
                bis = Time.time + 300f;
                while (Time.time < bis) yield return null;
                if (_wagen != null) Destroy(_wagen);
                RioKartenMarker.Loeschen(FluchtwagenMarker);
            }
        }
    }
}
