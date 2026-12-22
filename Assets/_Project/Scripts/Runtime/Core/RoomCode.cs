using System.Text;

namespace BaseGame.Core
{
    /// <summary>
    /// The room code rules: 6 characters from an alphabet with no look-alike letters,
    /// stored as "ABC234" and shown as "ABC-234". Typing ignores case, spaces and dashes.
    /// </summary>
    public static class RoomCode
    {
        public const string Alphabet = "ABCDEFGHJKMNPQRSTVWXYZ23456789";
        public const int Length = 6;

        /// <summary>Keeps only allowed characters, in upper case, at most <see cref="Length"/> of them.</summary>
        public static string Normalize(string typed)
        {
            if (string.IsNullOrEmpty(typed)) return string.Empty;
            var clean = new StringBuilder(Length);
            foreach (char c in typed)
            {
                char upper = char.ToUpperInvariant(c);
                if (Alphabet.IndexOf(upper) < 0) continue;
                clean.Append(upper);
                if (clean.Length == Length) break;
            }
            return clean.ToString();
        }

        /// <summary>True when the text is a complete, already normalised code.</summary>
        public static bool IsComplete(string code) => code != null && code.Length == Length && Normalize(code) == code;

        /// <summary>"ABC234" as "ABC-234". Anything incomplete is returned unchanged.</summary>
        public static string Format(string code) => IsComplete(code) ? code.Substring(0, 3) + "-" + code.Substring(3) : code;
    }
}
