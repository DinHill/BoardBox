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

        /// <summary>Accept a code, the shared invite URL, or the address after its redirect.</summary>
        public static string FromInput(string input)
        {
            if (string.IsNullOrEmpty(input) || !input.Contains("/")) return Normalize(input);
            if (!System.Uri.TryCreate(input.Trim(), System.UriKind.Absolute, out var url) ||
                (url.Scheme != "https" && url.Scheme != "http")) return string.Empty;

            string path = url.AbsolutePath.TrimEnd('/');
            string value;
            if (path.StartsWith("/r/", System.StringComparison.Ordinal)) value = path.Substring(3);
            else if (path.Length == 0 && url.Query.StartsWith("?room=", System.StringComparison.Ordinal))
                value = url.Query.Substring(6).Split('&')[0];
            else return string.Empty;

            string code = value.ToUpperInvariant();
            if (code.Length == Length + 1 && code[3] == '-') code = code.Remove(3, 1);
            return IsComplete(code) ? code : string.Empty;
        }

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
