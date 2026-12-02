using System;
using System.Text.RegularExpressions;

namespace Merso.One
{
    /// <summary>
    /// A 3-letter ISO-4217 currency code (USD, EUR, ...). The generated purchase wrappers
    /// take a Currency instead of a free string, so the code is checked before the event is sent.
    /// </summary>
    public readonly struct Currency : IEquatable<Currency>
    {
        static readonly Regex Iso4217 = new Regex("^[A-Z]{3}$", RegexOptions.CultureInvariant);

        public static readonly Currency Usd = new Currency("USD");
        public static readonly Currency Eur = new Currency("EUR");
        public static readonly Currency Gbp = new Currency("GBP");
        public static readonly Currency Jpy = new Currency("JPY");
        public static readonly Currency Brl = new Currency("BRL");

        readonly string code;

        Currency(string code)
        {
            this.code = code;
        }

        /// <summary>The uppercase ISO code, or null for the default Currency.</summary>
        public string Code => code;

        /// <summary>
        /// Builds a Currency from a 3-letter ISO code. The code is upper-cased first, so
        /// "usd" and "USD" both work, while anything that is not 3 letters ("US", "usd1") throws.
        /// The server expects the uppercase ISO code.
        /// </summary>
        public static Currency FromCode(string code)
        {
            var normalized = code == null ? null : code.ToUpperInvariant();
            if (normalized == null || !Iso4217.IsMatch(normalized))
            {
                throw new ArgumentException(
                    "Merso: '" + code + "' is not a 3-letter currency code (USD, EUR, ...).",
                    nameof(code));
            }

            return new Currency(normalized);
        }

        /// <summary>Value written to the payload.</summary>
        public string ToWireValue()
        {
            return code;
        }

        public bool Equals(Currency other)
        {
            return code == other.code;
        }

        public override bool Equals(object obj)
        {
            return obj is Currency other && Equals(other);
        }

        public override int GetHashCode()
        {
            return code == null ? 0 : code.GetHashCode();
        }

        public override string ToString()
        {
            return code ?? "";
        }
    }
}
