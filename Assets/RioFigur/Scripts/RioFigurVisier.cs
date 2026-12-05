using UnityEngine;

namespace Rio.Figur
{
    /// <summary>
    /// Fadenkreuz, Trefferzeichen und Munitionsanzeige.
    ///
    /// Gezeichnet wird mit OnGUI und ohne eine einzige Bilddatei: vier
    /// Striche und ein Punkt aus einem Pixel, den dieses Skript selbst
    /// anlegt. Das ist Absicht. Ein Fadenkreuz aus einer PNG-Datei
    /// braeuchte eine Leinwand, ein Material, einen Importeur und einen
    /// Platz im Repository - fuer vier Striche.
    ///
    /// Gezeigt wird es nur im Anschlag. Es oeffnet sich nach jedem
    /// Schuss und zieht sich wieder zusammen. Das ist keine Spielerei:
    /// es zeigt die Streuung, die RioFigurSchuss tatsaechlich rechnet.
    /// Wer ein enges Kreuz sieht, trifft auch eng.
    ///
    /// Fuer Mobile wird das spaeter durch eine richtige Leinwand
    /// ersetzt - OnGUI laeuft in jedem Bild und ist auf dem Telefon zu
    /// teuer. Zum Spielen am Rechner reicht es.
    /// </summary>
    [DisallowMultipleComponent]
    public class RioFigurVisier : MonoBehaviour
    {
        [Header("Fadenkreuz")]
        [Tooltip("Laenge der vier Striche in Bildpunkten.")]
        public float strich = 9f;

        [Tooltip("Luecke in der Mitte im Anschlag.")]
        public float luecke = 5f;

        [Tooltip("Wie weit das Kreuz nach einem Schuss aufgeht.")]
        public float rueckstoss = 9f;

        public float dicke = 2f;
        public Color farbe = new Color(1f, 1f, 1f, 0.85f);
        public Color trefferfarbe = new Color(1f, 0.25f, 0.2f, 0.95f);

        [Header("Anzeige")]
        public bool munitionZeigen = true;

        RioFigurWaffe _waffe;
        RioFigurSchuss _schuss;
        Texture2D _punkt;
        GUIStyle _schrift;
        float _offen;
        float _zuletztGeschossen = -99f;
        int _vorigeSchuesse = -1;

        void Awake()
        {
            _waffe = GetComponent<RioFigurWaffe>();
            _schuss = GetComponent<RioFigurSchuss>();
            _punkt = new Texture2D(1, 1);
            _punkt.SetPixel(0, 0, Color.white);
            _punkt.Apply();
        }

        void OnDestroy()
        {
            if (_punkt != null) Destroy(_punkt);
        }

        void Update()
        {
            if (_schuss == null) return;
            if (_schuss.Schuesse != _vorigeSchuesse)
            {
                if (_vorigeSchuesse >= 0 && _schuss.Schuesse < _vorigeSchuesse)
                {
                    _zuletztGeschossen = Time.time;
                    _offen = rueckstoss;
                }
                _vorigeSchuesse = _schuss.Schuesse;
            }
            // Das Aufgehen faellt schneller ab, als es entsteht - sonst
            // haengt das Kreuz hinter der Waffe her.
            _offen = Mathf.MoveTowards(_offen, 0f, 42f * Time.deltaTime);
        }

        void OnGUI()
        {
            if (_waffe == null || !_waffe.Gezogen) return;

            // Das Fadenkreuz gehoert zum Zielen, sonst zu nichts.
            //
            // Vorher stand es auch da, wenn die Figur die Waffe nur in
            // der Hand hielt und spazieren ging. Das sagt die Unwahrheit:
            // aus der Huefte zielt niemand auf die Bildmitte, und der
            // Schuss ginge auch nicht dorthin. Ein Kreuz, auf das kein
            // Verlass ist, ist schlimmer als keines.
            //
            // Die Munitionsanzeige bleibt: wie viele Schuesse noch im
            // Magazin sind, will man auch mit gesenkter Waffe wissen.
            if (!_waffe.Zielt)
            {
                if (munitionZeigen && _schuss != null) Munition();
                return;
            }

            float x = Screen.width * 0.5f;
            float y = Screen.height * 0.5f;
            float l = luecke + _offen;

            var alt = GUI.color;
            bool getroffen = _schuss != null
                          && Time.time - _schuss.LetzterTreffer < 0.22f;
            GUI.color = getroffen ? trefferfarbe : farbe;

            if (getroffen)
            {
                // Das Trefferzeichen steht schraeg. Ein gerades Kreuz
                // waere im Fadenkreuz nicht zu unterscheiden.
                Schraeg(x, y, l, strich * 0.8f, 1f);
                Schraeg(x, y, l, strich * 0.8f, -1f);
            }
            else
            {
                Strich(x - l - strich, y - dicke * 0.5f, strich, dicke);
                Strich(x + l, y - dicke * 0.5f, strich, dicke);
                Strich(x - dicke * 0.5f, y - l - strich, dicke, strich);
                Strich(x - dicke * 0.5f, y + l, dicke, strich);
                Strich(x - 1f, y - 1f, 2f, 2f);
            }
            GUI.color = alt;

            if (munitionZeigen && _schuss != null) Munition();
        }

        /// <summary>
        /// Ein Strich mit dunklem Rand.
        ///
        /// Der Rand ist nicht Zierde. In der Verfolgerkamera steht die
        /// Figur genau in der Bildmitte, also liegt das Fadenkreuz auf
        /// ihrem Ruecken - und ein weisses Kreuz auf einem weissen Hemd
        /// ist nicht zu sehen. Mit Rand liegt es auf allem lesbar:
        /// heller Himmel, dunkler Asphalt, Hemd.
        /// </summary>
        void Strich(float x, float y, float b, float h)
        {
            var vorn = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, vorn.a * 0.55f);
            GUI.DrawTexture(new Rect(x - 1f, y - 1f, b + 2f, h + 2f), _punkt);
            GUI.color = vorn;
            GUI.DrawTexture(new Rect(x, y, b, h), _punkt);
        }

        void Schraeg(float x, float y, float l, float laenge, float richtung)
        {
            // Aus kurzen Stuecken gesetzt: GUI.DrawTexture kann keine
            // Schraegen, und eine Matrix zu drehen waere fuer vier
            // Striche mehr Aufwand als Nutzen.
            int n = Mathf.CeilToInt(laenge);
            for (int i = 0; i < n; i++)
            {
                float d = l + i;
                Strich(x + d, y + d * richtung, dicke, dicke);
                Strich(x - d, y - d * richtung, dicke, dicke);
            }
        }

        void Munition()
        {
            if (_schrift == null)
            {
                _schrift = new GUIStyle(GUI.skin.label);
                _schrift.fontSize = 20;
                _schrift.alignment = TextAnchor.LowerRight;
                _schrift.normal.textColor = new Color(1f, 1f, 1f, 0.9f);
            }

            // Mit Waffenrad gibt es eine Reserve; dann steht sie hinter dem
            // Strich. Ohne (Reserve -1) wie vorher die Magazingroesse.
            string text = _schuss.Laedt
                ? "nachladen ..."
                : _schuss.Schuesse + " / " + (_schuss.Reserve >= 0 ? _schuss.Reserve : _schuss.magazin);
            var r = new Rect(Screen.width - 190f, Screen.height - 62f, 170f, 30f);

            var alt = _schrift.normal.textColor;
            if (!_schuss.Laedt && _schuss.Schuesse == 0)
                _schrift.normal.textColor = new Color(1f, 0.35f, 0.3f, 0.95f);
            GUI.Label(r, text, _schrift);
            _schrift.normal.textColor = alt;
        }
    }
}
