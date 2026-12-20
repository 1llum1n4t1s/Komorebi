using System.Globalization;
using Komorebi.ViewModels;

namespace Komorebi.Tests.ViewModels
{
    /// <summary>
    /// Preferences.DetectLocale（OS のカルチャから初期ロケールを決める処理）を検証する。
    /// 候補は Locale.Supported から作るため、言語を追加しても自動検出から漏れないことを固定する。
    /// </summary>
    public sealed class PreferencesLocaleTests
    {
        [Theory]
        // 追加された言語（以前は固定リストに無く、Catalan の OS でも en_US になっていた）
        [InlineData("ca-ES", "ca_ES")]
        [InlineData("ca", "ca_ES")]
        // 従来から検出できていた言語は結果が変わらない
        [InlineData("ja-JP", "ja_JP")]
        [InlineData("ja", "ja_JP")]
        [InlineData("en-US", "en_US")]
        [InlineData("en-GB", "en_US")]
        [InlineData("de-AT", "de_DE")]
        [InlineData("es-MX", "es_ES")]
        [InlineData("pt-PT", "pt_BR")]
        [InlineData("pt-BR", "pt_BR")]
        [InlineData("fil-PH", "fil_PH")]
        // 中国語は繁体字圏だけ zh_TW
        [InlineData("zh-CN", "zh_CN")]
        [InlineData("zh-SG", "zh_CN")]
        [InlineData("zh-TW", "zh_TW")]
        [InlineData("zh-HK", "zh_TW")]
        [InlineData("zh-MO", "zh_TW")]
        [InlineData("zh-Hant", "zh_TW")]
        [InlineData("zh-Hans", "zh_CN")]
        // 対応していない言語は en_US
        [InlineData("fr-CA", "fr_FR")]
        [InlineData("ar-SA", "en_US")]
        [InlineData("", "en_US")]
        public void DetectLocale_MapsCultureToSupportedLocale(string cultureName, string expected)
        {
            var culture = CultureInfo.GetCultureInfo(cultureName);

            Assert.Equal(expected, Preferences.DetectLocale(culture));
        }

        /// <summary>
        /// Locale.Supported に言語を足したのに検出側が追従しない、という食い違いを防ぐ。
        /// 地域付きのキー（例: ca_ES）は、対応するカルチャ名（ca-ES）からそのキーが検出されること。
        /// </summary>
        [Fact]
        public void DetectLocale_EverySupportedRegionalKey_IsDetectedFromItsOwnCulture()
        {
            foreach (var locale in Komorebi.Models.Locale.Supported)
            {
                if (!locale.Key.Contains('_'))
                    continue;

                var culture = CultureInfo.GetCultureInfo(locale.Key.Replace('_', '-'));

                Assert.Equal(locale.Key, Preferences.DetectLocale(culture));
            }
        }
    }
}
