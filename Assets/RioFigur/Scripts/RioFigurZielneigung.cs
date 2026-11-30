using UnityEngine;

namespace Rio.Figur
{
    /// <summary>
    /// Neigt den Oberkoerper dorthin, wo gezielt wird.
    ///
    /// Ohne das zeigt die Waffe immer waagerecht nach vorn, egal wohin
    /// die Kamera schaut. Man trifft trotzdem - der Schuss kommt aus der
    /// Kamera -, aber es sieht aus wie ein Fehler: das Fadenkreuz steht
    /// am Dach, die Pistole zeigt auf die Strasse.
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
               + "neigt. Der Blick reicht weiter als das - darueber zeigt "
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

        [Header("Bezug")]
        [Tooltip("Leer: Camera.main.")]
        public Transform kamera;

        /// <summary>Die Neigung in Grad, die gerade anliegt.</summary>
        public float Neigung { get; private set; }

        RioFigurWaffe _waffe;
        Animator _animator;
        Transform _lende;
        Transform _brust;
        float _gewicht;

        void Awake()
        {
            _waffe = GetComponent<RioFigurWaffe>();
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
            _brust = _animator.GetBoneTransform(HumanBodyBones.Chest);

            if (_lende == null && _brust == null)
            {
                Debug.LogWarning("[Rio] Weder Spine noch Chest im Avatar. "
                               + "Zielneigung bleibt aus.", this);
                enabled = false;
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
            if (auge == null) { Neigung = 0f; return; }

            // Der Winkel unter der Waagerechten. Positiv heisst nach
            // unten, weil eine Drehung um die eigene Rechte den
            // Oberkoerper dann nach vorn kippt.
            float blick = -Mathf.Asin(Mathf.Clamp(auge.forward.y, -1f, 1f)) * Mathf.Rad2Deg;
            Neigung = Mathf.Clamp(blick, -grenze, grenze) * _gewicht;

            // Gedreht wird um die eigene Rechte, nicht um die der Kamera.
            // Ein Mensch beugt sich in seiner eigenen Ebene; um die
            // Kameraachse gedreht wuerde er sich beim Seitwaertslaufen
            // zur Seite legen.
            Kippen(_lende, Neigung * anteilLende);
            Kippen(_brust, Neigung * (1f - anteilLende));
        }

        /// <summary>
        /// Legt eine Drehung auf einen Knochen, ohne die Haltung aus der
        /// Animation zu verwerfen.
        ///
        /// Erst die neue Drehung, dann die alte: so kommt die Neigung
        /// oben drauf. Umgekehrt waere sie im System des Knochens, und
        /// der steht in jeder Haltung anders.
        /// </summary>
        void Kippen(Transform knochen, float grad)
        {
            if (knochen == null || Mathf.Abs(grad) < 0.001f) return;
            knochen.rotation = Quaternion.AngleAxis(grad, transform.right) * knochen.rotation;
        }
    }
}
