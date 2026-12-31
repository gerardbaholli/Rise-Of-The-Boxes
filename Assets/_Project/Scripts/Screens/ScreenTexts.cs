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

        /// <summary>Title, text for the keyboard, text for the gamepad, text for the finger.</summary>
        private static readonly (string Title, string Keys, string Gamepad, string Touch)[] Lessons =
        {
            ("Gira intorno alla torre",
                "Tieni premuto A o D. La colonna davanti a te è quella attiva.",
                "Muovi la levetta sinistra. La colonna davanti a te è quella attiva.",
                "Fai scorrere il dito a destra o a sinistra. La colonna davanti a te è quella attiva."),
            ("Lancia la sfera",
                "Premi Spazio o fai clic: la sfera cade nella colonna davanti a te. Ne scende una sola alla volta.",
                "Premi il tasto in basso: la sfera cade nella colonna davanti a te. Ne scende una sola alla volta.",
                "Fai scorrere il dito verso il basso: la sfera cade nella colonna davanti a te. Ne scende una sola alla volta."),
            ("Abbina colore e simbolo",
                "Se la cornice è chiusa, la sfera spezza quel cubo e tutti gli uguali che si toccano. Se è aperta, diventa un cubo in più.", null, null),
            ("Cambia idea in volo",
                "Lancia la sfera, poi gira: finché scende puoi ancora scegliere un’altra colonna.", null, null),
            ("Falla scendere subito",
                "Mentre cade, premi di nuovo Spazio o fai clic: accelera e resta nella sua colonna, anche se giri.",
                "Mentre cade, premi di nuovo il tasto in basso: accelera e resta nella sua colonna, anche se giri.",
                "Mentre cade, scorri di nuovo verso il basso: accelera e resta nella sua colonna, anche se giri."),
            ("Tieni libera la cima",
                "Ogni {0} secondi sale una riga. Quando una colonna supera l’anello, la partita finisce.", null, null)
        };

        public static string LessonTitle(int index) => Lessons[index].Title;

        /// <summary>Without words of its own, a gamepad or a finger gets the ones of the keyboard.</summary>
        public static string Lesson(int index, InputScheme scheme, float rowInterval)
        {
            string text = scheme switch
            {
                InputScheme.Gamepad => Lessons[index].Gamepad,
                InputScheme.Touch => Lessons[index].Touch,
                _ => null
            };

            return string.Format(Italian, text ?? Lessons[index].Keys, rowInterval.ToString("0.#", Italian));
        }

        public static string Number(int value) => value.ToString("#,0", Italian);

        /// <summary>A number that changes under the eyes of the player: every digit is this wide, in parts of the size of the text. The dots are not.</summary>
        public static string SteadyNumber(int value, float digit)
        {
            string open = "<mspace=" + digit.ToString(CultureInfo.InvariantCulture) + "em>";
            return open + Number(value).Replace(".", "</mspace>." + open) + "</mspace>";
        }

        public static string Gain(int points, int blocks) => blocks > 1 ? "+" + Number(points) + " catena di " + blocks : "+" + Number(points);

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
