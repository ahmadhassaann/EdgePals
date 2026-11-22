using TMPro;

namespace EdgePals.UI
{
    /// <summary>
    /// Builds short texts with names in them ("Luna passed you!") into a reusable char array and
    /// hands it to TextMeshPro without creating strings. Numbers alone should use TMP's own
    /// <c>SetText("{0}", value)</c> instead.
    /// </summary>
    public sealed class CharBuffer
    {
        private readonly char[] _chars;

        public int Length { get; private set; }

        public CharBuffer(int capacity = 96)
        {
            _chars = new char[capacity];
        }

        public CharBuffer Clear()
        {
            Length = 0;
            return this;
        }

        public CharBuffer Append(string text)
        {
            if (text == null)
            {
                return this;
            }

            for (int i = 0; i < text.Length && Length < _chars.Length; i++)
            {
                _chars[Length++] = text[i];
            }

            return this;
        }

        public CharBuffer Append(int value)
        {
            if (value < 0)
            {
                Append('-');
                value = -value;
            }

            int start = Length;
            do
            {
                if (Length >= _chars.Length)
                {
                    break;
                }

                _chars[Length++] = (char)('0' + value % 10);
                value /= 10;
            }
            while (value > 0);

            // Digits went in backwards.
            for (int a = start, b = Length - 1; a < b; a++, b--)
            {
                char t = _chars[a];
                _chars[a] = _chars[b];
                _chars[b] = t;
            }

            return this;
        }

        public CharBuffer Append(char c)
        {
            if (Length < _chars.Length)
            {
                _chars[Length++] = c;
            }

            return this;
        }

        /// <summary>Appends <paramref name="template"/>, replacing every "{name}" with <paramref name="name"/>.</summary>
        public CharBuffer AppendTemplate(string template, string name)
        {
            if (template == null)
            {
                return this;
            }

            for (int i = 0; i < template.Length; i++)
            {
                if (template[i] == '{' && i + 5 < template.Length && template[i + 1] == 'n' && template[i + 2] == 'a' &&
                    template[i + 3] == 'm' && template[i + 4] == 'e' && template[i + 5] == '}')
                {
                    Append(name);
                    i += 5;
                    continue;
                }

                Append(template[i]);
            }

            return this;
        }

        public void ApplyTo(TMP_Text text)
        {
            text.SetCharArray(_chars, 0, Length);
        }
    }
}
