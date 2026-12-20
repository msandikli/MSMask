using MSMask.Core.Models;
using MSMask.Core.Patterns;

namespace MSMask.Core.Tests
{
    /// <summary>
    /// Unit tests for the address rules.
    /// </summary>
    public class AddressRulesTests
    {
        /// <summary>
        /// Runs the default rules and returns (kind, text) pairs, which are easy to compare in assertions.
        /// </summary>
        /// <param name="text">The line of text to search.</param>
        /// <returns>The resolved matches as (kind, text) pairs, from left to right.</returns>
        private static List<(string Kind, string Text)> KindsTexts(string text) =>
            PatternMatcher.FindMatches(text).Select(m => (m.Kind, m.Text)).ToList();

        /// <summary>
        /// The street part of an address is found with its door, floor and flat numbers; the district and the
        /// city after it are left to the NER model.
        /// </summary>
        [Theory]
        [InlineData("Atatürk Cad. No:82 Karşıyaka / İzmir", "Atatürk Cad. No:82")]
        [InlineData("Fevzi Çakmak Sok. No:7 Konak / İzmir", "Fevzi Çakmak Sok. No:7")]
        [InlineData("Zübeyde Hanım Bulvarı No:150", "Zübeyde Hanım Bulvarı No:150")]
        [InlineData("Menekşe Mah. No:13 Of / Trabzon", "Menekşe Mah. No:13")]
        [InlineData("Cumhuriyet Mah. Atatürk Cad. No:12 Daire:5", "Cumhuriyet Mah. Atatürk Cad. No:12 Daire:5")]
        [InlineData("Cumhuriyet Mahallesi, Gazi Caddesi No: 12/4 Kat 3", "Cumhuriyet Mahallesi, Gazi Caddesi No: 12/4 Kat 3")]
        [InlineData("15 Temmuz Sk. No:3 D:8", "15 Temmuz Sk. No:3 D:8")]
        [InlineData("75. Yıl Cd. No:21A", "75. Yıl Cd. No:21A")]
        [InlineData("Bağdat Caddesi'nde buluşalım", "Bağdat Caddesi")]
        [InlineData("Evka-4 Mahallesi 138/1 Sokak No:6 D:12 Bornova/İzmir", "Evka-4 Mahallesi 138/1 Sokak No:6 D:12")]
        [InlineData("Kemalpaşa OSB 3. Cadde No:44 Kemalpaşa/İzmir", "Kemalpaşa OSB 3. Cadde No:44")]
        [InlineData("Işıkkent Ayakkabıcılar Sitesi 4. Blok No:12 Bornova", "Işıkkent Ayakkabıcılar Sitesi 4. Blok No:12")]
        [InlineData("Tırazlı Mahallesi 214 ada 7 parsel'deki arazi", "Tırazlı Mahallesi 214 ada 7 parsel")]
        public void FindMatches_StreetAddress_IsFound(string text, string value)
        {
            Assert.Contains((Kinds.Adres, value), KindsTexts(text));
        }

        /// <summary>
        /// A field label in front of the address is not masked with it.
        /// </summary>
        [Theory]
        [InlineData("Adres: Lale Sok. No:45")]
        [InlineData("Teslimat Adresi Lale Sok. No:45")]
        public void FindMatches_LabelBeforeAddress_IsNotIncluded(string text)
        {
            Assert.Equal([(Kinds.Adres, "Lale Sok. No:45")], KindsTexts(text));
        }

        /// <summary>
        /// A word with an apostrophe in front of the street name, such as the owner's name, is not masked with it.
        /// </summary>
        [Fact]
        public void FindMatches_PossessiveBeforeAddress_IsNotIncluded()
        {
            Assert.Equal([(Kinds.Adres, "Tırazlı Mahallesi")], KindsTexts("İsmail Ünlü'nün Tırazlı Mahallesi"));
        }

        /// <summary>
        /// Only the code of a postal code field is masked.
        /// </summary>
        [Theory]
        [InlineData("Posta Kodu: 34710", "34710")]
        [InlineData("posta kodu 06100", "06100")]
        public void FindMatches_PostalCode_IsFound(string text, string value)
        {
            Assert.Equal([(Kinds.Adres, value)], KindsTexts(text));
        }

        /// <summary>
        /// Lines that only look like addresses are not reported: a number after another label, a lower-case
        /// word before a street type, a street type inside a longer word, a postal code that is too long, an estate
        /// name without a street part, and a land registry number without a street part.
        /// </summary>
        [Theory]
        [InlineData("Fatura No: 104")]
        [InlineData("Takip No:4103 6689")]
        [InlineData("T.C. Kimlik No:")]
        [InlineData("bu sokak çok sessiz")]
        [InlineData("Sokaklar boştu")]
        [InlineData("Posta Kodu: 347101")]
        [InlineData("Karşıyaka / İzmir")]
        [InlineData("Web Sitesi")]
        [InlineData("Haber Sitesi'nde okudum")]
        [InlineData("214 ada 7 parsel")]
        public void FindMatches_NotAnAddress_IsIgnored(string text)
        {
            Assert.DoesNotContain(KindsTexts(text), m => m.Kind == Kinds.Adres);
        }

        /// <summary>
        /// A phone number written after the address keeps its own kind, because the address rules have the
        /// lowest priority.
        /// </summary>
        [Fact]
        public void FindMatches_PhoneAfterAddress_KeepsBothKinds()
        {
            List<(string Kind, string Text)> matches = KindsTexts("Lale Sok. No:45 Tel: 0532 123 45 67");

            Assert.Equal([(Kinds.Adres, "Lale Sok. No:45"), (Kinds.Telefon, "0532 123 45 67")], matches);
        }
    }
}