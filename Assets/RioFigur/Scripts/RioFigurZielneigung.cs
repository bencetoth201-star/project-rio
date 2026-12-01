using UnityEngine;

namespace Rio.Figur
{
    /// <summary>
    /// Dreht den Oberkoerper so, dass der Lauf auf das Fadenkreuz zeigt.
    ///
    /// Ohne das zeigt die Waffe irgendwohin, egal wohin die Kamera
    /// schaut. Man trifft trotzdem - der Schuss kommt aus der Kamera -,
    /// aber es sieht aus wie ein Fehler: das Fadenkreuz steht am Dach,
    /// die Pistole zeigt auf die Strasse.
    ///
    /// Gerechnet wird GESCHLOSSEN: gemessen wird, wohin der Lauf
    /// gerade wirklich zeigt, und genau die Differenz zur Blickrichtung
    /// wird weggedreht. Vorher war es offen - nur die Neigung der
    /// Kamera wurde nach unten durchgereicht -, und das liess einen
    /// Fehler stehen, den niemand sah, bis er im Bild stand:
    ///
    ///   Koerper gegen Kamera   0,0 Grad
    ///   Lauf gegen Kamera    -19,5 Grad waagrecht, 16,2 Grad hoch
    ///
    /// Die Ursache ist die Maske der Waffenebene. Mixamos Zielhaltung
    /// steht in gedrehter Schuetzenstellung - die Huefte 14,5 Grad
    /// verdreht -, und die Maske laesst die Huefte nicht durch; die
    /// kommt aus der Grundebene und steht gerade. Damit fehlt dem
    /// Oberkoerper genau diese Drehung. Offen gerechnet muesste man sie
    /// als Zahl nachtragen und bei jedem neuen Clip neu messen.
    /// Geschlossen faellt sie von selbst heraus.
    ///
    /// Gemacht wird das hier von Hand und nicht mit Animation Rigging.
    /// Das Paket kann es schoener, braucht aber ein Rig aus Knochen,
    /// Zwangsbedingungen und einer zweiten Hierarchie - fuer eine
    /// einzige Drehung um eine einzige Achse. Zwei Knochen anzufassen
    /// ist hier das kleinere Uebel.
    ///
    /// Es muss in LateUpdate passieren. Der Animator schreibt die
    /// Knochen zwischen Update und LateUpdate; wer vorher dreht, wird
    /// von ihm im selben Bild wieder ueberschrieben.
    /// </summary>
    [DisallowMultipleComponent]
    public class RioFigurZielneigung : MonoBehaviour
    {
        [Header("Wie weit")]
        [Tooltip("Groesster Winkel in Grad, um den sich der Oberkoerper "
               + "dreht. Der Blick reicht weiter als das - darueber zeigt "
               + "die Waffe nicht mehr genau auf das Fadenkreuz, dafuer "
               + "knickt die Figur nicht in der Mitte ein.")]
        public float grenze = 50f;

        [Tooltip("Welcher Anteil der Neigung auf die Lende geht, der Rest "
               + "auf den Brustkorb. Ein Mensch beugt sich mehr im "
               + "Brustkorb als in der Lende.")]
        [Range(0f, 1f)]
        public float anteilLende = 0.35f;

        [Tooltip("Anteil der Neigung, solange nur gehalten und nicht "
               + "gezielt wird. Aus der Huefte schaut man nicht starr "
               + "gerade, aber auch nicht voll durch.")]
        [Range(0f, 1f)]
        public float anteilHuefte = 0.35f;

        [Tooltip("Sekunden fuer das Ein- und Ausblenden.")]
        public float blende = 0.14f;

        [Header("Rueckstoss")]
        [Tooltip("Wie weit die Waffe beim Schuss nach oben schlaegt.")]
        public float rueckstoss = 7.5f;

        [Tooltip("Sekunden, bis der Schlag abgeklungen ist.")]
        public float rueckstossDauer = 0.18f;

        [Header("Bezug")]
        [Tooltip("Leer: Camera.main.")]
        public Transform kamera;

        [Tooltip("Wohin der Lauf im System des Handknochens zeigt. Die "
               + "Waffe haengt starr an der Hand, also ist das ein "
               + "fester Wert. Er gehoert zur Einpassung in "
               + "Tools/blender/figur_waffen.py (LAUF_RUHE) und wird "
               + "nur zusammen mit ihr neu gemessen.")]
        public Vector3 laufInHand = new Vector3(-0.13125f, 0.88116f, 0.45424f);

        /// <summary>Die Neigung in Grad, die gerade anliegt.</summary>
        public float Neigung { get; private set; }

        RioFigurWaffe _waffe;
        RioFigurSchuss _schuss;
        Animator _animator;
        Transform _lende;
        Transform _brust;
        Transform _hand;
        float _gewicht;
        float _schlag;
        int _vorigeSchuesse = -1;

        void Awake()
        {
            _waffe = GetComponent<RioFigurWaffe>();
            _schuss = GetComponent<RioFigurSchuss>();
            _animator = GetComponent<Animator>();

            if (_animator == null || !_animator.isHuman)
            {
                Debug.LogWarning("[Rio] Zielneigung braucht einen Humanoid-Avatar. "
                               + "Im Import der FBX das Rig auf Humanoid stellen.", this);
                enabled = false;
                return;
            }

            // Ueber die Humanoid-Zuordnung, nicht ueber Knochennamen. Wer
            // im Blender-Generator umbenennt, soll das hier nicht merken.
            _lende = _animator.GetBoneTransform(HumanBodyBones.Spine);
            _brust = _animator.GetBoneTransform(HumanBodyBones.Chest)
                  ?? _animator.GetBoneTransform(HumanBodyBones.UpperChest);
            _hand = _animator.GetBoneTransform(HumanBodyBones.RightHand);

            if (_brust == null)
                Debug.Log("[Rio] Kein Chest im Avatar - der Ausgleich beim "
                        + "Zielen geht ganz auf die Lende. Das funktioniert, "
                        + "sieht aber steifer aus. Wer es schoener will, "
                        + "ordnet Chest im Humanoid-Import zu.", this);

            if (_lende == null && _brust == null)
            {
                Debug.LogWarning("[Rio] Weder Spine noch Chest im Avatar. "
                               + "Zielneigung bleibt aus.", this);
                enabled = false;
            }
        }

        void Update()
        {
            // Ein Schuss ist daran zu erkennen, dass die Munition
            // abnimmt. Das ist stabiler als ein eigenes Ereignis: beim
            // Nachladen steigt sie, und nur das Abnehmen ist ein Schuss.
            if (_schuss != null)
            {
                if (_schuss.Schuesse != _vorigeSchuesse)
                {
                    if (_vorigeSchuesse >= 0 && _schuss.Schuesse < _vorigeSchuesse)
                        _schlag = rueckstoss;
                    _vorigeSchuesse = _schuss.Schuesse;
                }
                _schlag = Mathf.MoveTowards(
                    _schlag, 0f,
                    rueckstoss * Time.deltaTime / Mathf.Max(rueckstossDauer, 0.0001f));
            }
        }

        void LateUpdate()
        {
            float ziel = 0f;
            if (_waffe != null && _waffe.Gezogen)
                ziel = _waffe.Zielt ? 1f : anteilHuefte;

            _gewicht = Mathf.MoveTowards(_gewicht, ziel,
                                         Time.deltaTime / Mathf.Max(blende, 0.0001f));

            if (_gewicht <= 0.0005f) { Neigung = 0f; return; }

            Transform auge = kamera != null ? kamera
                           : Camera.main != null ? Camera.main.transform : null;
            if (auge == null || _hand == null) { Neigung = 0f; return; }

            // Wohin der Lauf gerade zeigt, und wohin er zeigen soll.
            Vector3 lauf = _hand.TransformDirection(laufInHand).normalized;
            Vector3 soll = auge.forward;

            // Die kuerzeste Drehung von dem einen auf das andere. Sie
            // deckt beides ab, die Seite und die Hoehe, und sie braucht
            // keine Annahme darueber, was der Clip mit dem Koerper macht.
            Quaternion dreh = Quaternion.FromToRotation(lauf, soll);
            dreh.ToAngleAxis(out float winkel, out Vector3 achse);
            if (winkel > 180f) winkel -= 360f;
            if (float.IsNaN(achse.x) || achse.sqrMagnitude < 1e-8f)
            {
                Neigung = 0f;
                return;
            }

            winkel = Mathf.Clamp(winkel, -grenze, grenze) * _gewicht;
            Neigung = winkel;

            // Aufgeteilt wird nur auf Knochen, die den Arm auch tragen.
            //
            // Das klingt selbstverstaendlich, war es aber nicht: in
            // unserem Avatar ist Chest gar nicht zugeordnet. Der Knochen
            // steht im Skelett (Hips > Spine > Chest > RightShoulder),
            // nur findet ihn GetBoneTransform nicht, und Kippen tat an
            // ihm nichts. Damit kam vom Ausgleich genau anteilLende an,
            // also 35 Prozent - und 65 Prozent des Fehlers blieben
            // stehen. Im Bild sah das aus, als zeige die Waffe weiter
            // nach links.
            float aufLende = anteilLende;
            float aufBrust = 1f - anteilLende;
            bool lendeTraegt = _lende != null && _hand.IsChildOf(_lende);
            bool brustTraegt = _brust != null && _hand.IsChildOf(_brust);
            if (!brustTraegt && lendeTraegt) { aufLende = 1f; aufBrust = 0f; }
            else if (!lendeTraegt && brustTraegt) { aufLende = 0f; aufBrust = 1f; }
            else if (!lendeTraegt && !brustTraegt) { Neigung = 0f; return; }

            // Der Rueckstoss kommt obendrauf: ein Schlag nach oben um
            // die eigene Rechte. Er haengt nicht am Gewicht, denn
            // geschossen wird auch aus der Huefte.
            Kippen(_lende, achse, winkel * aufLende);
            Kippen(_brust, achse, winkel * aufBrust);
            if (_schlag > 0.001f)
            {
                Kippen(_lende, transform.right, -_schlag * aufLende);
                Kippen(_brust, transform.right, -_schlag * aufBrust);
            }
        }

        /// <summary>
        /// Legt eine Drehung auf einen Knochen, ohne die Haltung aus der
        /// Animation zu verwerfen.
        ///
        /// Erst die neue Drehung, dann die alte: so kommt die Neigung
        /// oben drauf. Umgekehrt waere sie im System des Knochens, und
        /// der steht in jeder Haltung anders.
        ///
        /// Die Brust haengt an der Lende. Wer erst die Lende dreht und
        /// danach die Brust, bekommt an der Brust beides - genau das ist
        /// gewollt, denn zusammen sollen sie die volle Drehung ergeben.
        /// </summary>
        void Kippen(Transform knochen, Vector3 achse, float grad)
        {
            if (knochen == null || Mathf.Abs(grad) < 0.001f) return;
            knochen.rotation = Quaternion.AngleAxis(grad, achse) * knochen.rotation;
        }
    }
}
