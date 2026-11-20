using System;

namespace EdgePals.Network
{
    /// <summary>A friendly room code: three parts picked from buttons, never typed (P11).</summary>
    public struct RoomCode : IEquatable<RoomCode>
    {
        /// <summary>Index into <see cref="NetWords.CodeAdjectives"/>.</summary>
        public byte Word1;

        /// <summary>Index into <see cref="NetWords.CodeAnimals"/>.</summary>
        public byte Word2;

        /// <summary>10 to 99.</summary>
        public byte Number;

        public RoomCode(int word1, int word2, int number)
        {
            Word1 = (byte)word1;
            Word2 = (byte)word2;
            Number = (byte)number;
        }

        public bool IsValid => Word1 < NetWords.CodeAdjectives.Length && Word2 < NetWords.CodeAnimals.Length && Number >= 10 && Number <= 99;

        /// <summary>"SUNNY-CAT-42". Allocates; for display and session properties only.</summary>
        public override string ToString()
        {
            return IsValid ? NetWords.CodeAdjectives[Word1].ToUpperInvariant() + "-" + NetWords.CodeAnimals[Word2].ToUpperInvariant() + "-" + Number : "?";
        }

        public bool Equals(RoomCode other)
        {
            return Word1 == other.Word1 && Word2 == other.Word2 && Number == other.Number;
        }

        public override bool Equals(object obj)
        {
            return obj is RoomCode other && Equals(other);
        }

        public override int GetHashCode()
        {
            return (Word1 << 16) | (Word2 << 8) | Number;
        }

        public static RoomCode Random(System.Random random)
        {
            return new RoomCode(random.Next(NetWords.CodeAdjectives.Length), random.Next(NetWords.CodeAnimals.Length), random.Next(10, 100));
        }
    }

    /// <summary>
    /// The only words children ever see from other players (P11): room codes and generated
    /// nicknames, from short, friendly, easy-to-read lists. There is no free text anywhere.
    /// </summary>
    public static class NetWords
    {
        /// <summary>Room code first words (16, so the picker is a 4x4 grid of big buttons).</summary>
        public static readonly string[] CodeAdjectives =
        {
            "Sunny", "Happy", "Brave", "Bouncy", "Fluffy", "Jolly", "Lucky", "Merry",
            "Sparkly", "Speedy", "Cosy", "Bubbly", "Snowy", "Sandy", "Rainbow", "Cheery"
        };

        /// <summary>Room code second words (16).</summary>
        public static readonly string[] CodeAnimals =
        {
            "Cat", "Dog", "Bunny", "Duck", "Fox", "Panda", "Frog", "Owl",
            "Bear", "Chick", "Koala", "Otter", "Puppy", "Kitten", "Seal", "Llama"
        };

        private static readonly string[] NickAdjectives =
        {
            "Brave", "Happy", "Speedy", "Sunny", "Fluffy", "Jolly", "Bouncy", "Clever",
            "Cheery", "Lucky", "Merry", "Zippy", "Gentle", "Sparkly", "Cosy", "Bubbly"
        };

        private static readonly string[] NickAnimals =
        {
            "Bunny", "Puppy", "Kitty", "Pup", "Fox", "Panda", "Duckling", "Hedgehog",
            "Otter", "Owl", "Chick", "Koala", "Lamb", "Seal", "Cub", "Hamster"
        };

        public static int NicknameAdjectives => NickAdjectives.Length;

        public static int NicknameAnimals => NickAnimals.Length;

        /// <summary>"Brave Bunny 12" from three small numbers (what the network sends).</summary>
        public static string Nickname(int adjective, int animal, int number)
        {
            return NickAdjectives[Math.Abs(adjective) % NickAdjectives.Length] + " " + NickAnimals[Math.Abs(animal) % NickAnimals.Length] + " " +
                   Math.Max(1, Math.Min(99, number));
        }

        /// <summary>Parses "SUNNY-CAT-42" (case-insensitive). For tests and session properties.</summary>
        public static bool TryParse(string text, out RoomCode code)
        {
            code = default;
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }

            string[] parts = text.Split('-');
            if (parts.Length != 3)
            {
                return false;
            }

            int a = Array.FindIndex(CodeAdjectives, w => string.Equals(w, parts[0], StringComparison.OrdinalIgnoreCase));
            int b = Array.FindIndex(CodeAnimals, w => string.Equals(w, parts[1], StringComparison.OrdinalIgnoreCase));
            if (a < 0 || b < 0 || !int.TryParse(parts[2], out int n))
            {
                return false;
            }

            code = new RoomCode(a, b, n);
            return code.IsValid;
        }
    }
}
