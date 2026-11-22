using System;

namespace EdgePals.UI
{
    /// <summary>
    /// The adult gate's rules (P10), separate from its screen so they can be unit-tested: hold
    /// a button for <see cref="HoldSeconds"/>, then answer a times-table question from 6x6 to
    /// 9x9 - easy for an adult, hard for a young child - typed on a number pad (no multiple
    /// choice to guess from). A wrong answer gives a new question.
    /// </summary>
    public sealed class ParentGate
    {
        public const float HoldSeconds = 3f;
        private const int MaxDigits = 3;

        private readonly Random _random;
        private float _held;

        public ParentGate(int seed)
        {
            _random = new Random(seed);
            NewQuestion();
        }

        public int A { get; private set; }

        public int B { get; private set; }

        public string Typed { get; private set; } = string.Empty;

        /// <summary>The hold step is done; the question is showing.</summary>
        public bool HoldComplete => _held >= HoldSeconds;

        public float HoldProgress => Math.Min(1f, _held / HoldSeconds);

        public bool Passed { get; private set; }

        /// <summary>Holding the button: add time. Letting go resets the hold.</summary>
        public void Hold(float seconds, bool pressed)
        {
            if (HoldComplete)
            {
                return;
            }

            _held = pressed ? _held + seconds : 0f;
        }

        public void NewQuestion()
        {
            A = _random.Next(6, 10);
            B = _random.Next(6, 10);
            Typed = string.Empty;
        }

        public void TypeDigit(int digit)
        {
            if (!HoldComplete || digit < 0 || digit > 9 || Typed.Length >= MaxDigits)
            {
                return;
            }

            Typed += (char)('0' + digit);
        }

        public void Delete()
        {
            if (Typed.Length > 0)
            {
                Typed = Typed.Substring(0, Typed.Length - 1);
            }
        }

        /// <summary>Checks the typed answer. Wrong: a new question. Returns true when the gate opens.</summary>
        public bool Submit()
        {
            if (!HoldComplete || Typed.Length == 0)
            {
                return false;
            }

            if (int.TryParse(Typed, out int answer) && answer == A * B)
            {
                Passed = true;
                return true;
            }

            NewQuestion();
            return false;
        }
    }
}
