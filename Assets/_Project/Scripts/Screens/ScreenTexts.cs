using System.Globalization;

namespace RiseOfTheBoxes.Monolith
{
    /// <summary>
    /// Every text that the code writes on the pages. The fixed ones are in UI/MonolithScreens.uxml: together they are all there is to translate.
    /// </summary>
    internal static class ScreenTexts
    {
        private static readonly CultureInfo Italian = MakeItalian();

        public const string Next = "Avanti";
        public const string StartPlaying = "Inizia a giocare";

        /// <summary>Title, text for the keyboard, text for the gamepad.</summary>
        public static readonly (string Title, string Keyboard, string Gamepad)[] Lessons =
        {
            ("Gira intorno alla torre",
                "Tieni premuto A o D. La colonna davanti a te è quella attiva.",
                "Muovi la levetta sinistra. La colonna davanti a te è quella attiva."),
            ("La sfera parte da sola",
                "Cade nella colonna davanti a te. Ne scende una sola alla volta.",
                "Cade nella colonna davanti a te. Ne scende una sola alla volta."),
            ("Abbina colore e simbolo",
                "Se la cornice è chiusa, la sfera spezza quel cubo e tutti gli uguali che si toccano. Se è aperta, diventa un cubo in più.",
                "Se la cornice è chiusa, la sfera spezza quel cubo e tutti gli uguali che si toccano. Se è aperta, diventa un cubo in più."),
            ("Cambia idea in volo",
                "Mentre la sfera scende puoi ancora girare e scegliere un’altra colonna.",
                "Mentre la sfera scende puoi ancora girare e scegliere un’altra colonna."),
            ("Falla scendere subito",
                "Premi Spazio: la sfera accelera e resta nella sua colonna, anche se giri.",
                "Premi il tasto in basso: la sfera accelera e resta nella sua colonna, anche se giri."),
            ("Tieni libera la cima",
                "Ogni {0} secondi sale una riga. Quando una colonna supera l’anello, la partita finisce.",
                "Ogni {0} secondi sale una riga. Quando una colonna supera l’anello, la partita finisce.")
        };

        public static string Lesson(int index, bool isGamepad, float rowInterval)
        {
            string text = isGamepad ? Lessons[index].Gamepad : Lessons[index].Keyboard;
            return string.Format(Italian, text, rowInterval.ToString("0.#", Italian));
        }

        public static string Number(int value) => value.ToString("#,0", Italian);

        public static string BestBefore(int best) => "Prima era " + Number(best);

        public static string Best(int best) => "Record personale " + Number(best);

        private static CultureInfo MakeItalian()
        {
            // Written by hand, so that it is the same also on a computer without Italian.
            var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
            culture.NumberFormat.NumberGroupSeparator = ".";
            culture.NumberFormat.NumberDecimalSeparator = ",";
            return culture;
        }
    }
}
