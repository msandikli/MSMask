using MSMask.Core.Models;

namespace MSMask.Core.Rules
{
    /// <summary>
    /// Builds the rules that find phone numbers: Turkish numbers (mobile and landline) and numbers in the
    /// international format of other countries.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A Turkish number has a 3-digit area code starting with 2, 3, 4, 5 or 8, followed by 7 digits written
    /// as 3-2-2 or 3-4. Groups may be separated by a space, "." or "-".
    /// </para>
    /// <para>
    /// A number without a prefix (+90, 90 or 0) must have a separator or parentheses around the area code;
    /// otherwise every 10-digit order number would be reported as a phone number.
    /// </para>
    /// <para>
    /// OCR tolerances: "+" read as "4" or "*", and the leading "0" read as "O" or "o". After an explicit
    /// "+90" the ten national digits may be split by a space at any place, because OCR sometimes cuts a long
    /// run of small digits into two words (for example <c>+905388 739083</c>).
    /// </para>
    /// <para>
    /// A number of another country is only found in the international format: "+", a country code
    /// of 1–3 digits and the national number, 8–15 digits in total (ITU-T E.164), for example
    /// <c>+44 20 7946 0958</c> or <c>+91 1472004612</c>. Without the "+" it cannot be told apart from
    /// any other long number.
    /// </para>
    /// </remarks>
    public static class PhoneRules
    {
        /// <summary>
        /// An optional separator between digit groups.
        /// </summary>
        private const string Sep = "[ .\\-]?";

        /// <summary>
        /// The 3-digit area code (mobile 5xx, landline 2xx–4xx, 8xx).
        /// </summary>
        private const string Area = "[2-58][0-9]{2}";

        /// <summary>
        /// The 7-digit subscriber number written as 3-2-2 or 3-4, not followed by another digit.
        /// </summary>
        private const string Rest = "[0-9]{3}" + Sep + "(?:[0-9]{2}" + Sep + "[0-9]{2}|[0-9]{4})(?![0-9])";

        /// <summary>
        /// The prefix: "+90" (or "*90"), "490" or "430" (misread "+90", with "9" also read as "3"; only before
        /// exactly ten digits), "90", "0",
        /// or "O"/"o" (misread "0", only before an area code).
        /// </summary>
        private const string Prefix =
            "(?:[+*]\\s?90" +
            "|(?<![0-9+])4[39]0(?=[2-58][0-9]{9}(?![0-9]))" +
            "|(?<![0-9+])90" +
            "|(?<![0-9+])0" +
            "|(?<![A-Za-z0-9+])[Oo](?=" + Sep + "\\(?\\s?[2-58]))";

        /// <summary>
        /// A Turkish number after an explicit "+90" (or "*90"): an area code digit and nine more digits, with
        /// one optional space before any of them. The "+" makes a phone number likely enough that the grouping
        /// of <see cref="Rest"/> is not required, so a run cut by OCR at an arbitrary place is still found.
        /// </summary>
        private const string PlusSplit = "[+*] ?90 ?[2-58](?: ?[0-9]){9}(?![0-9])";

        /// <summary>
        /// A number in the international format of a country other than Turkey (+90 is left to the Turkish
        /// rules): "+", a country code and up to five digit groups, each optionally in parentheses and
        /// separated by one space, "." or "-".
        /// </summary>
        private const string International =
            "(?<![0-9A-Za-z+])\\+(?!\\s?90)[1-9][0-9]{0,2}(?:[ .\\-]?\\(?[0-9]{1,14}\\)?){1,5}(?![0-9])";

        /// <summary>
        /// Creates the phone rules in the order they are run.
        /// </summary>
        /// <returns>A new list of five rules, all with priority 5.</returns>
        public static List<PatternRule> Create() =>
        [
            // 0532 123 45 67, +90 532 123 45 67, 0 (532) 123-45-67
            new RegexRule("phone_prefixed", Kinds.Telefon, 5, PatternRule.CreateRegex(
                Prefix + Sep + "(?:\\(\\s?" + Area + "\\s?\\)|" + Area + ")" + Sep + Rest)),
            // +905388 739083 (one long run cut by OCR at an arbitrary place)
            new RegexRule("phone_plus_split", Kinds.Telefon, 5, PatternRule.CreateRegex(PlusSplit)),
            // (0212) 345 67 89
            new RegexRule("phone_paren0", Kinds.Telefon, 5, PatternRule.CreateRegex(
                "(?<![0-9+])\\(\\s?[0O]\\s?" + Area + "\\s?\\)" + Sep + Rest)),
            // (532) 123 45 67 and 532 123 45 67; a separator after the area code is required.
            new RegexRule("phone_bare", Kinds.Telefon, 5, PatternRule.CreateRegex(
                "(?<![0-9+])(?:\\(\\s?" + Area + "\\s?\\)\\s?|" + Area + "[ .\\-])" + Rest)),
            // +44 20 7946 0958, +1 (555) 123-4567, +91 1472004612
            new RegexRule("phone_intl", Kinds.Telefon, 5, PatternRule.CreateRegex(International),
                filter: t => t.Count(char.IsAsciiDigit) is >= 8 and <= 15),
        ];
    }
}
