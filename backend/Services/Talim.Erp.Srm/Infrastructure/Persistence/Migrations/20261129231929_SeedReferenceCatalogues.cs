using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Talim.Erp.Srm.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Data-only migration: seeds the reference catalogues — every sovereign country (the 193 UN members plus
    /// Palestine and Vatican City), every ISO 4217 currency in circulation, and the languages the organisation
    /// works in. No schema change.
    /// <para>
    /// Every insert is <c>ON CONFLICT DO NOTHING</c> with no conflict target, so a row that already exists under
    /// ANY unique index — Countries has two (Code, NormalizedName) — wins, untouched. That is what makes it safe
    /// against production as it really is: hand-entered rows, possibly under a different name, possibly retired
    /// and hidden from the curation UI. Nothing is updated or re-activated. A fresh database gets the complete
    /// catalogue; production gets only what it lacks.
    /// </para>
    /// <para>
    /// The data lives here, frozen with the migration, on purpose: a later edit to a shared list would silently
    /// change what a fresh database receives without a migration recording it. To change the catalogue, write a
    /// new migration. Rows production already held use production's exact names (Turkey, British Pound
    /// Sterling, …) so every environment agrees with it. The integration tests read these same arrays.
    /// </para>
    /// <para>
    /// Raw SQL, so no domain event fires and no activity-log row is written — intended, as with
    /// <c>DerivePartnerRiskLevelFromScore</c>: this is reference data, not a business transition.
    /// </para>
    /// </summary>
    public partial class SeedReferenceCatalogues : Migration
    {
        /// <summary>
        /// The <c>CreatedBy</c> stamped on every row this migration inserts. Audit columns normally hold a user's
        /// id; this is the codebase's first <c>system:</c> actor — it says "inserted by a migration, not a
        /// person" and lets ops find exactly what the seed added
        /// (<c>WHERE "CreatedBy" = 'system:seed-catalogues'</c>).
        /// </summary>
        public const string CreatedByMarker = "system:seed-catalogues";

        /// <summary>ISO 3166-1 alpha-3 code and short English name.</summary>
        public static readonly IReadOnlyList<(string Code, string Name)> Countries =
        [
        ("AFG", "Afghanistan"),
        ("ALB", "Albania"),
        ("DZA", "Algeria"),
        ("AND", "Andorra"),
        ("AGO", "Angola"),
        ("ATG", "Antigua and Barbuda"),
        ("ARG", "Argentina"),
        ("ARM", "Armenia"),
        ("AUS", "Australia"),
        ("AUT", "Austria"),
        ("AZE", "Azerbaijan"),
        ("BHS", "Bahamas"),
        ("BHR", "Bahrain"),
        ("BGD", "Bangladesh"),
        ("BRB", "Barbados"),
        ("BLR", "Belarus"),
        ("BEL", "Belgium"),
        ("BLZ", "Belize"),
        ("BEN", "Benin"),
        ("BTN", "Bhutan"),
        ("BOL", "Bolivia"),
        ("BIH", "Bosnia and Herzegovina"),
        ("BWA", "Botswana"),
        ("BRA", "Brazil"),
        ("BRN", "Brunei"),
        ("BGR", "Bulgaria"),
        ("BFA", "Burkina Faso"),
        ("BDI", "Burundi"),
        ("KHM", "Cambodia"),
        ("CMR", "Cameroon"),
        ("CAN", "Canada"),
        ("CPV", "Cape Verde"),
        ("CAF", "Central African Republic"),
        ("TCD", "Chad"),
        ("CHL", "Chile"),
        ("CHN", "China"),
        ("COL", "Colombia"),
        ("COM", "Comoros"),
        ("CRI", "Costa Rica"),
        ("HRV", "Croatia"),
        ("CUB", "Cuba"),
        ("CYP", "Cyprus"),
        ("CZE", "Czechia"),
        ("COD", "DR Congo"),
        ("DNK", "Denmark"),
        ("DJI", "Djibouti"),
        ("DMA", "Dominica"),
        ("DOM", "Dominican Republic"),
        ("ECU", "Ecuador"),
        ("EGY", "Egypt"),
        ("SLV", "El Salvador"),
        ("GNQ", "Equatorial Guinea"),
        ("ERI", "Eritrea"),
        ("EST", "Estonia"),
        ("SWZ", "Eswatini"),
        ("ETH", "Ethiopia"),
        ("FJI", "Fiji"),
        ("FIN", "Finland"),
        ("FRA", "France"),
        ("GAB", "Gabon"),
        ("GMB", "Gambia"),
        ("GEO", "Georgia"),
        ("DEU", "Germany"),
        ("GHA", "Ghana"),
        ("GRC", "Greece"),
        ("GRD", "Grenada"),
        ("GTM", "Guatemala"),
        ("GIN", "Guinea"),
        ("GNB", "Guinea-Bissau"),
        ("GUY", "Guyana"),
        ("HTI", "Haiti"),
        ("HND", "Honduras"),
        ("HUN", "Hungary"),
        ("ISL", "Iceland"),
        ("IND", "India"),
        ("IDN", "Indonesia"),
        ("IRN", "Iran"),
        ("IRQ", "Iraq"),
        ("IRL", "Ireland"),
        ("ISR", "Israel"),
        ("ITA", "Italy"),
        ("CIV", "Ivory Coast"),
        ("JAM", "Jamaica"),
        ("JPN", "Japan"),
        ("JOR", "Jordan"),
        ("KAZ", "Kazakhstan"),
        ("KEN", "Kenya"),
        ("KIR", "Kiribati"),
        ("KWT", "Kuwait"),
        ("KGZ", "Kyrgyzstan"),
        ("LAO", "Laos"),
        ("LVA", "Latvia"),
        ("LBN", "Lebanon"),
        ("LSO", "Lesotho"),
        ("LBR", "Liberia"),
        ("LBY", "Libya"),
        ("LIE", "Liechtenstein"),
        ("LTU", "Lithuania"),
        ("LUX", "Luxembourg"),
        ("MDG", "Madagascar"),
        ("MWI", "Malawi"),
        ("MYS", "Malaysia"),
        ("MDV", "Maldives"),
        ("MLI", "Mali"),
        ("MLT", "Malta"),
        ("MHL", "Marshall Islands"),
        ("MRT", "Mauritania"),
        ("MUS", "Mauritius"),
        ("MEX", "Mexico"),
        ("FSM", "Micronesia"),
        ("MDA", "Moldova"),
        ("MCO", "Monaco"),
        ("MNG", "Mongolia"),
        ("MNE", "Montenegro"),
        ("MAR", "Morocco"),
        ("MOZ", "Mozambique"),
        ("MMR", "Myanmar"),
        ("NAM", "Namibia"),
        ("NRU", "Nauru"),
        ("NPL", "Nepal"),
        ("NLD", "Netherlands"),
        ("NZL", "New Zealand"),
        ("NIC", "Nicaragua"),
        ("NER", "Niger"),
        ("NGA", "Nigeria"),
        ("PRK", "North Korea"),
        ("MKD", "North Macedonia"),
        ("NOR", "Norway"),
        ("OMN", "Oman"),
        ("PAK", "Pakistan"),
        ("PLW", "Palau"),
        ("PSE", "Palestine"),
        ("PAN", "Panama"),
        ("PNG", "Papua New Guinea"),
        ("PRY", "Paraguay"),
        ("PER", "Peru"),
        ("PHL", "Philippines"),
        ("POL", "Poland"),
        ("PRT", "Portugal"),
        ("QAT", "Qatar"),
        ("COG", "Republic of the Congo"),
        ("ROU", "Romania"),
        ("RUS", "Russia"),
        ("RWA", "Rwanda"),
        ("KNA", "Saint Kitts and Nevis"),
        ("LCA", "Saint Lucia"),
        ("VCT", "Saint Vincent and the Grenadines"),
        ("WSM", "Samoa"),
        ("SMR", "San Marino"),
        ("STP", "Sao Tome and Principe"),
        ("SAU", "Saudi Arabia"),
        ("SEN", "Senegal"),
        ("SRB", "Serbia"),
        ("SYC", "Seychelles"),
        ("SLE", "Sierra Leone"),
        ("SGP", "Singapore"),
        ("SVK", "Slovakia"),
        ("SVN", "Slovenia"),
        ("SLB", "Solomon Islands"),
        ("SOM", "Somalia"),
        ("ZAF", "South Africa"),
        ("KOR", "South Korea"),
        ("SSD", "South Sudan"),
        ("ESP", "Spain"),
        ("LKA", "Sri Lanka"),
        ("SDN", "Sudan"),
        ("SUR", "Suriname"),
        ("SWE", "Sweden"),
        ("CHE", "Switzerland"),
        ("SYR", "Syria"),
        ("TJK", "Tajikistan"),
        ("TZA", "Tanzania"),
        ("THA", "Thailand"),
        ("TLS", "Timor-Leste"),
        ("TGO", "Togo"),
        ("TON", "Tonga"),
        ("TTO", "Trinidad and Tobago"),
        ("TUN", "Tunisia"),
        ("TUR", "Turkey"),
        ("TKM", "Turkmenistan"),
        ("TUV", "Tuvalu"),
        ("UGA", "Uganda"),
        ("UKR", "Ukraine"),
        ("ARE", "United Arab Emirates"),
        ("GBR", "United Kingdom"),
        ("USA", "United States"),
        ("URY", "Uruguay"),
        ("UZB", "Uzbekistan"),
        ("VUT", "Vanuatu"),
        ("VAT", "Vatican City"),
        ("VEN", "Venezuela"),
        ("VNM", "Vietnam"),
        ("YEM", "Yemen"),
        ("ZMB", "Zambia"),
        ("ZWE", "Zimbabwe"),
        ];

        /// <summary>
        /// ISO 4217 currencies in circulation. Scoped independently of the countries: a currency is here if a
        /// partner or project might hold or transact in it (so HKD, MOP, TWD). Excluded: funds, metals and
        /// special codes (XAU, XDR, BOV, CLF, …); VED, a redenomination of VES; replaced or withdrawn codes
        /// (HRK, BGN, ANG, SLL, ZWL, MRO, STD, CUC); SVC (El Salvador uses USD).
        /// </summary>
        public static readonly IReadOnlyList<(string Code, string Name)> Currencies =
        [
        ("AFN", "Afghan Afghani"),
        ("ALL", "Albanian Lek"),
        ("DZD", "Algerian Dinar"),
        ("AOA", "Angolan Kwanza"),
        ("ARS", "Argentine Peso"),
        ("AMD", "Armenian Dram"),
        ("AWG", "Aruban Florin"),
        ("AUD", "Australian Dollar"),
        ("AZN", "Azerbaijani Manat"),
        ("BSD", "Bahamian Dollar"),
        ("BHD", "Bahraini Dinar"),
        ("BDT", "Bangladeshi Taka"),
        ("BBD", "Barbadian Dollar"),
        ("BYN", "Belarusian Ruble"),
        ("BZD", "Belize Dollar"),
        ("BMD", "Bermudian Dollar"),
        ("BTN", "Bhutanese Ngultrum"),
        ("BOB", "Bolivian Boliviano"),
        ("BAM", "Bosnia and Herzegovina Convertible Mark"),
        ("BWP", "Botswana Pula"),
        ("BRL", "Brazilian Real"),
        ("GBP", "British Pound Sterling"),
        ("BND", "Brunei Dollar"),
        ("BIF", "Burundian Franc"),
        ("XPF", "CFP Franc"),
        ("KHR", "Cambodian Riel"),
        ("CAD", "Canadian Dollar"),
        ("CVE", "Cape Verdean Escudo"),
        ("XCG", "Caribbean Guilder"),
        ("KYD", "Cayman Islands Dollar"),
        ("XAF", "Central African CFA Franc"),
        ("CLP", "Chilean Peso"),
        ("CNY", "Chinese Yuan"),
        ("COP", "Colombian Peso"),
        ("KMF", "Comorian Franc"),
        ("CDF", "Congolese Franc"),
        ("CRC", "Costa Rican Colon"),
        ("CUP", "Cuban Peso"),
        ("CZK", "Czech Koruna"),
        ("DKK", "Danish Krone"),
        ("DJF", "Djiboutian Franc"),
        ("DOP", "Dominican Peso"),
        ("XCD", "East Caribbean Dollar"),
        ("EGP", "Egyptian Pound"),
        ("ERN", "Eritrean Nakfa"),
        ("ETB", "Ethiopian Birr"),
        ("EUR", "Euro"),
        ("FKP", "Falkland Islands Pound"),
        ("FJD", "Fijian Dollar"),
        ("GMD", "Gambian Dalasi"),
        ("GEL", "Georgian Lari"),
        ("GHS", "Ghanaian Cedi"),
        ("GIP", "Gibraltar Pound"),
        ("GTQ", "Guatemalan Quetzal"),
        ("GNF", "Guinean Franc"),
        ("GYD", "Guyanese Dollar"),
        ("HTG", "Haitian Gourde"),
        ("HNL", "Honduran Lempira"),
        ("HKD", "Hong Kong Dollar"),
        ("HUF", "Hungarian Forint"),
        ("ISK", "Icelandic Krona"),
        ("INR", "Indian Rupee"),
        ("IDR", "Indonesian Rupiah"),
        ("IRR", "Iranian Rial"),
        ("IQD", "Iraqi Dinar"),
        ("ILS", "Israeli New Shekel"),
        ("JMD", "Jamaican Dollar"),
        ("JPY", "Japanese Yen"),
        ("JOD", "Jordanian Dinar"),
        ("KZT", "Kazakhstani Tenge"),
        ("KES", "Kenyan Shilling"),
        ("KWD", "Kuwaiti Dinar"),
        ("KGS", "Kyrgyzstani Som"),
        ("LAK", "Lao Kip"),
        ("LBP", "Lebanese Pound"),
        ("LSL", "Lesotho Loti"),
        ("LRD", "Liberian Dollar"),
        ("LYD", "Libyan Dinar"),
        ("MOP", "Macanese Pataca"),
        ("MKD", "Macedonian Denar"),
        ("MGA", "Malagasy Ariary"),
        ("MWK", "Malawian Kwacha"),
        ("MYR", "Malaysian Ringgit"),
        ("MVR", "Maldivian Rufiyaa"),
        ("MRU", "Mauritanian Ouguiya"),
        ("MUR", "Mauritian Rupee"),
        ("MXN", "Mexican Peso"),
        ("MDL", "Moldovan Leu"),
        ("MNT", "Mongolian Tugrik"),
        ("MAD", "Moroccan Dirham"),
        ("MZN", "Mozambican Metical"),
        ("MMK", "Myanmar Kyat"),
        ("NAD", "Namibian Dollar"),
        ("NPR", "Nepalese Rupee"),
        ("TWD", "New Taiwan Dollar"),
        ("NZD", "New Zealand Dollar"),
        ("NIO", "Nicaraguan Cordoba"),
        ("NGN", "Nigerian Naira"),
        ("KPW", "North Korean Won"),
        ("NOK", "Norwegian Krone"),
        ("OMR", "Omani Rial"),
        ("PKR", "Pakistani Rupee"),
        ("PAB", "Panamanian Balboa"),
        ("PGK", "Papua New Guinean Kina"),
        ("PYG", "Paraguayan Guarani"),
        ("PEN", "Peruvian Sol"),
        ("PHP", "Philippine Peso"),
        ("PLN", "Polish Zloty"),
        ("QAR", "Qatari Riyal"),
        ("RON", "Romanian Leu"),
        ("RUB", "Russian Ruble"),
        ("RWF", "Rwandan Franc"),
        ("SHP", "Saint Helena Pound"),
        ("WST", "Samoan Tala"),
        ("STN", "Sao Tome and Principe Dobra"),
        ("SAR", "Saudi Riyal"),
        ("RSD", "Serbian Dinar"),
        ("SCR", "Seychellois Rupee"),
        ("SLE", "Sierra Leonean Leone"),
        ("SGD", "Singapore Dollar"),
        ("SBD", "Solomon Islands Dollar"),
        ("SOS", "Somali Shilling"),
        ("ZAR", "South African Rand"),
        ("KRW", "South Korean Won"),
        ("SSP", "South Sudanese Pound"),
        ("LKR", "Sri Lankan Rupee"),
        ("SDG", "Sudanese Pound"),
        ("SRD", "Surinamese Dollar"),
        ("SZL", "Swazi Lilangeni"),
        ("SEK", "Swedish Krona"),
        ("CHF", "Swiss Franc"),
        ("SYP", "Syrian Pound"),
        ("TJS", "Tajikistani Somoni"),
        ("TZS", "Tanzanian Shilling"),
        ("THB", "Thai Baht"),
        ("TOP", "Tongan Paanga"),
        ("TTD", "Trinidad and Tobago Dollar"),
        ("TND", "Tunisian Dinar"),
        ("TRY", "Turkish Lira"),
        ("TMT", "Turkmenistani Manat"),
        ("AED", "UAE Dirham"),
        ("USD", "US Dollar"),
        ("UGX", "Ugandan Shilling"),
        ("UAH", "Ukrainian Hryvnia"),
        ("UYU", "Uruguayan Peso"),
        ("UZS", "Uzbekistani Som"),
        ("VUV", "Vanuatu Vatu"),
        ("VES", "Venezuelan Bolivar"),
        ("VND", "Vietnamese Dong"),
        ("XOF", "West African CFA Franc"),
        ("YER", "Yemeni Rial"),
        ("ZMW", "Zambian Kwacha"),
        ("ZWG", "Zimbabwe Gold"),
        ];

        /// <summary>
        /// Languages, weighted to the Middle East, Africa and Muslim-majority countries plus the world's most
        /// spoken. Arabic is one entry — no dialects. The ISO 639-3 mapping and synonyms (Farsi = Persian,
        /// Fulani = Fula) live in docs/superpowers/specs/2026-11-30-seed-reference-catalogues-design.md.
        /// </summary>
        public static readonly IReadOnlyList<string> Languages =
        [
        "Arabic",
        "English",
        "French",
        "Spanish",
        "Portuguese",
        "Russian",
        "Chinese (Mandarin)",
        "Hindi",
        "Urdu",
        "Bengali",
        "Punjabi",
        "Sindhi",
        "Balochi",
        "Saraiki",
        "Kashmiri",
        "Pashto",
        "Dari",
        "Persian",
        "Kurdish",
        "Turkish",
        "Azerbaijani",
        "Uzbek",
        "Kazakh",
        "Kyrgyz",
        "Tajik",
        "Turkmen",
        "Uyghur",
        "Tatar",
        "Chechen",
        "Albanian",
        "Bosnian",
        "Hebrew",
        "Malay",
        "Indonesian",
        "Javanese",
        "Sundanese",
        "Tamil",
        "Sinhala",
        "Dhivehi",
        "Nepali",
        "Burmese",
        "Rohingya",
        "Somali",
        "Swahili",
        "Hausa",
        "Yoruba",
        "Igbo",
        "Fula",
        "Amharic",
        "Oromo",
        "Tigrinya",
        "Afar",
        "Tamazight (Berber)",
        "Wolof",
        "Mandinka",
        "Bambara",
        "Kanuri",
        "Zarma",
        "Comorian",
        "Malagasy",
        "Lingala",
        "Kinyarwanda",
        "Kirundi",
        "Zulu",
        "Tagalog",
        "German",
        "Japanese",
        "Korean",
        "Vietnamese",
        "Italian",
        "Marathi",
        "Telugu",
        "Gujarati",
        ];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(CodedInsert("Countries", Countries));
            migrationBuilder.Sql(CodedInsert("Currencies", Currencies));
            migrationBuilder.Sql(LanguagesInsert());
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Deliberately empty. Once deployed, seeded rows are referenced through Restrict foreign keys
            // (Cities, Partners, Projects, Contacts, …), so deleting them would fail on any row in use; and in
            // production the seed only filled gaps — the rows it skipped were never its to remove.
        }

        private static string CodedInsert(string table, IReadOnlyList<(string Code, string Name)> rows)
        {
            var values = string.Join(",\n  ", rows.Select(r => $"({Literal(r.Name)}, {Literal(r.Code)})"));
            return $"""
                INSERT INTO "{table}" ("Id", "Name", "Code", "IsActive", "CreatedOnUtc", "CreatedBy")
                SELECT gen_random_uuid(), v.name, v.code, true, now(), {Literal(CreatedByMarker)}
                FROM (VALUES
                  {values}
                ) AS v(name, code)
                ON CONFLICT DO NOTHING;
                """;
        }

        private static string LanguagesInsert()
        {
            var values = string.Join(",\n  ", Languages.Select(n => $"({Literal(n)})"));
            return $"""
                INSERT INTO "Languages" ("Id", "Name", "IsActive", "CreatedOnUtc", "CreatedBy")
                SELECT gen_random_uuid(), v.name, true, now(), {Literal(CreatedByMarker)}
                FROM (VALUES
                  {values}
                ) AS v(name)
                ON CONFLICT DO NOTHING;
                """;
        }

        /// <summary>A SQL string literal. Every value is a constant above, but quotes are still escaped so a
        /// future name such as "Cote d'Ivoire" cannot break the statement.</summary>
        private static string Literal(string value) => "'" + value.Replace("'", "''", StringComparison.Ordinal) + "'";
    }
}
