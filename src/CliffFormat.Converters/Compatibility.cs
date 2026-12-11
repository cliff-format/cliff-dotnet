#if NETSTANDARD2_0

namespace System.Runtime.CompilerServices
{
    internal static class IsExternalInit
    {
    }
}

namespace System
{
    internal static class StringCompatibilityExtensions
    {
        public static bool Contains(this string value, char character)
        {
            return value.IndexOf(character) >= 0;
        }

        public static bool StartsWith(this string value, char character)
        {
            return value.Length > 0 && value[0] == character;
        }

        public static bool EndsWith(this string value, char character)
        {
            return value.Length > 0 && value[value.Length - 1] == character;
        }
    }
}
#endif
