using MSMask.Core.Models;

namespace MSMask.Core.Rules
{
    /// <summary>
    /// Builds the rules that find the street part of Turkish addresses and postal codes.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A Turkish street address is written as one or more named parts, each followed by its type:
    /// <c>Cumhuriyet Mah. Atatürk Cad. No:12 Daire:5</c>. A part has one to three name words that start with a
    /// capital letter or a digit (<c>Fevzi Çakmak Cad.</c>, <c>15 Temmuz Sok.</c>, <c>Evka-4 Mahallesi</c>,
    /// <c>138/1 Sokak</c>), then one of the types <c>Mah.</c>/<c>Mahallesi</c>,
    /// <c>Cad.</c>/<c>Cadde</c>/<c>Caddesi</c>/<c>Cd.</c>, <c>Sok.</c>/<c>Sokak</c>/<c>Sokağı</c>/<c>Sk.</c>,
    /// <c>Bulvarı</c>/<c>Bul.</c>/<c>Blv.</c> or <c>Blok</c>. A part may start with the name of a housing estate
    /// (<c>Işıkkent Ayakkabıcılar Sitesi 4. Blok</c>).
    /// </para>
    /// <para>
    /// The door, floor and flat numbers that follow (<c>No:12</c>, <c>Kat:3</c>, <c>Daire:5</c>, <c>D:5</c>,
    /// <c>No:12/4</c>) and a land registry number (<c>214 ada 7 parsel</c>) belong to the address.
    /// </para>
    /// <para>
    /// A number such as <c>No:104</c> is only taken after a street part. On its own it is too common:
    /// "Fatura No:", "Takip No:" and "T.C. Kimlik No:" all use the same word.
    /// </para>
    /// <para>
    /// A name word cannot contain an apostrophe. A word with a suffix, such as the owner's name in
    /// <c>İsmail Ünlü'nün Tırazlı Mahallesi</c>, is therefore not taken as part of the street name.
    /// </para>
    /// <para>
    /// The district and the city (<c>Kadıköy / İstanbul</c>) are not part of this kind; the NER model reports
    /// them as <see cref="Kinds.Konum"/>.
    /// </para>
    /// </remarks>
    public static class AddressRules
    {
        /// <summary>
        /// The upper-case letters of the Turkish alphabet, as a character class body.
        /// </summary>
        private const string Upper = "A-ZÇĞİÖŞÜ";

        /// <summary>
        /// The lower-case letters of the Turkish alphabet, including the circumflex vowels, as a character class body.
        /// </summary>
        private const string Lower = "a-zçğıöşüâîû";

        /// <summary>
        /// One word of a street name: a capital letter or a digit, then letters or digits, optional pieces joined
        /// with a hyphen or a slash ("Evka-4", "138/1"), and an optional period ("75. Yıl"). The word
        /// "Adres"/"Adresi" is not a name word, so a field label in front of the address is not masked with it.
        /// </summary>
        private const string NameWord =
            "(?!Adres)[" + Upper + "0-9][" + Upper + Lower + "0-9]*(?:[-/][" + Upper + Lower + "0-9]+)*\\.?";

        /// <summary>
        /// The type of a street part, not followed by another letter.
        /// </summary>
        private const string Type =
            "(?:Mah\\.|Mahalles[iı]|Cad\\.|Cadde|Caddes[iı]|Cd\\.|Sok\\.|Sokak|Soka[ğg][ıi]|Sk\\.|Bulvar[ıi]|Bul\\.|Blv\\.|Blok)" +
            "(?![" + Upper + Lower + "])";

        /// <summary>
        /// The name of a housing estate in front of a street part, for example <c>Işıkkent Ayakkabıcılar Sitesi</c>.
        /// It is only taken together with the part that follows it, because words such as "Web Sitesi" are common.
        /// </summary>
        private const string Estate = "(?:" + NameWord + "\\s+){1,3}Sitesi,?\\s+";

        /// <summary>
        /// One named street part, for example <c>Atatürk Cad.</c>; it must not start inside another word.
        /// </summary>
        private const string Part =
            "(?<![" + Upper + Lower + "0-9])(?:" + Estate + ")?(?:" + NameWord + "\\s+){1,3}" + Type;

        /// <summary>
        /// A door, floor or flat number, for example <c>No:12</c>, <c>No: 12/4</c>, <c>Kat 3</c> or <c>D:5</c>,
        /// or a land registry number such as <c>214 ada 7 parsel</c>.
        /// </summary>
        private const string Detail =
            "(?:(?:No|Kat|Daire|D)\\.?\\s*:?\\s*[0-9]+[A-Za-z]?(?:\\s*/\\s*[0-9]+[A-Za-z]?)?(?![0-9])" +
            "|[0-9]+\\s+[Aa]da\\s+[0-9]+\\s+[Pp]arsel(?![" + Upper + Lower + "]))";

        /// <summary>
        /// Creates the address rules in the order they are run.
        /// </summary>
        /// <returns>A new list of two rules, both with priority 6, so that every other kind wins an overlap.</returns>
        public static List<PatternRule> Create() =>
        [
            // Cumhuriyet Mah. Atatürk Cad. No:12 Daire:5
            new RegexRule("street", Kinds.Adres, 6, PatternRule.CreateRegex(
                Part + "(?:\\s*,?\\s*" + Part + ")*(?:\\s*,?\\s*" + Detail + ")*")),
            // Posta Kodu: 34710; only the code is masked.
            new RegexRule("postal_code", Kinds.Adres, 6, PatternRule.CreateRegex(
                "(?i:posta\\s*kodu)\\s*:?\\s*(?<v>[0-9]{5})(?![0-9])"), group: "v"),
        ];
    }
}