using System;
using UnityEngine;

namespace RiseOfTheBoxes.Monolith
{
    /// <summary>
    /// Every number of a setting: background, mist, ambient cube, sun, lights, warnings, tone. MonolithDirector sends it to the shaders.
    /// The colours of the enamels are not here: they belong to the materials of the blocks.
    /// </summary>
    [CreateAssetMenu(fileName = "Palette_Nuova", menuName = "Rise Of The Boxes/Palette Monolith")]
    public sealed class MonolithPalette : ScriptableObject
    {
        public const int GlowChannels = 8;

        /// <summary>A colour and how strong its light is.</summary>
        [Serializable]
        public struct Tint
        {
            [Tooltip("Colore, come si vede a schermo.")]
            public Color colour;

            [Tooltip("Intensità: moltiplica il colore in spazio lineare.")]
            public float strength;

            public Tint(Color colour, float strength)
            {
                this.colour = colour;
                this.strength = strength;
            }

            public Vector4 ToLinear()
            {
                Color linear = colour.linear;
                return new Vector4(linear.r * strength, linear.g * strength, linear.b * strength, 1f);
            }
        }

        [Header("Sfondo")]
        [Tooltip("Quattro colori, dal basso verso l'alto dello schermo.")]
        public Color[] background = new Color[4];

        [Tooltip("Altezza sullo schermo (0 in basso, 1 in alto) di ciascuno dei quattro colori.")]
        public Vector4 backgroundStops = new Vector4(0f, 0.4f, 0.78f, 1.08f);

        [Tooltip("Disco del sole o della luna: x e y sullo schermo, raggio, opacità. Opacità 0 = nessun disco.")]
        public Vector4 disc;

        [Tooltip("Colore del disco.")]
        public Color discColour = Color.black;

        [Header("Foschia")]
        [Tooltip("Foschia con la distanza dalla torre: raggio di inizio, raggio di fine, curva, massimo.")]
        public Vector4 mistByDistance = new Vector4(18f, 40f, 1.15f, 0.94f);

        [Tooltip("Foschia dal basso: quota di inizio, quota di fine, massimo, raggio oltre il quale agisce.")]
        public Vector4 mistByHeight = new Vector4(-3.4f, -8.5f, 0.95f, 12f);

        [Tooltip("Colore della foschia bassa. È anche il colore dietro i testi dell'HUD.")]
        public Color mistColour = Color.white;

        [Header("Luce ambiente, legata alla camera")]
        public Tint ambientRight;
        public Tint ambientLeft;
        public Tint ambientUp;
        public Tint ambientDown;
        public Tint ambientFront;
        public Tint ambientBack;

        [Header("Sole")]
        [Tooltip("Colore e intensità della luce direzionale.")]
        public Tint sun;

        [Tooltip("Azimut del sole rispetto alla camera, in gradi: positivo = da sinistra.")]
        public float sunAzimuth = 42f;

        [Tooltip("Altezza del sole sull'orizzonte, in gradi.")]
        public float sunElevation = 44f;

        [Header("Luci della torre")]
        [Tooltip("Otto canali: 1 linea calda, 2 colonna attiva, 3 tacche di avviso, 4 quadrante, 5 anello di pericolo, 6 lampade, 7 lancetta. Il canale 0 è spento.")]
        public Tint[] glow = new Tint[GlowChannels];

        [Tooltip("Colori di avviso: stabile, attenzione, critico.")]
        public Tint[] warnings = new Tint[3];

        [Header("Resa")]
        [Tooltip("Quanto è neutra la luce sugli smalti: 1 = i colori dei cubi non prendono la tinta dell'ambiente.")]
        [Range(0f, 1f)] public float neutral = 0.75f;

        [Tooltip("Luminosità dei cubi rispetto alla torre.")]
        public float blockGain = 1.02f;

        [Tooltip("Quanto schiarire gli smalti sul lato in ombra della torre, perché i colori restino leggibili anche lì.")]
        [Range(0f, 2f)] public float enamelLift = 0.9f;

        [Tooltip("Esposizione lineare. Non agisce dal vivo: si cambia in Volume_Valle, oppure in MonolithLook perché resti quando la scena viene ricostruita.")]
        public float exposure = 1.36f;

        [Tooltip("Intensità del bagliore. Come l'esposizione, si cambia in Volume_Valle o in MonolithLook.")]
        public float bloom = 0.2f;

        [Tooltip("Scurimento dei bordi quando non c'è pericolo, usato per calcolare quello del pericolo. Per cambiarlo a riposo: Volume_Valle o MonolithLook.")]
        [Range(0f, 1f)] public float vignette = 0.08f;

        [Tooltip("Saturazione: 1 = invariata. Come l'esposizione, si cambia in Volume_Valle o in MonolithLook.")]
        public float saturation = 1.06f;

        private void OnValidate()
        {
            // The shaders read arrays of a fixed length.
            if (background == null || background.Length != 4)
                Array.Resize(ref background, 4);

            if (glow == null || glow.Length != GlowChannels)
                Array.Resize(ref glow, GlowChannels);

            if (warnings == null || warnings.Length != 3)
                Array.Resize(ref warnings, 3);
        }
    }
}
