using System;

namespace TaskbarLogiBattery.Tests
{
    static class LanguageTests
    {
        public static void All()
        {
            Runner.Test("language: Windows display language picks the UI language", () =>
            {
                Runner.Equal(L.Lang.Chinese, L.FromCulture("zh"), "zh");
                Runner.Equal(L.Lang.Chinese, L.FromCulture("ZH"), "ZH");
                Runner.Equal(L.Lang.Turkish, L.FromCulture("tr"), "tr");
                Runner.Equal(L.Lang.English, L.FromCulture("en"), "en");
                Runner.Equal(L.Lang.English, L.FromCulture("de"), "de");
                Runner.Equal(L.Lang.English, L.FromCulture(""), "empty");
                Runner.Equal(L.Lang.English, L.FromCulture(null), "null");
            });

            Runner.Test("language: stored setting overrides Windows, unknown values follow it", () =>
            {
                foreach (L.Lang system in new[] { L.Lang.English, L.Lang.Turkish, L.Lang.Chinese })
                {
                    Runner.Equal(system, L.Resolve(0, system), "0 on " + system);
                    Runner.Equal(L.Lang.Turkish, L.Resolve(1, system), "1 on " + system);
                    Runner.Equal(L.Lang.English, L.Resolve(2, system), "2 on " + system);
                    Runner.Equal(L.Lang.Chinese, L.Resolve(3, system), "3 on " + system);
                    Runner.Equal(system, L.Resolve(4, system), "4 on " + system);
                    Runner.Equal(system, L.Resolve(-1, system), "-1 on " + system);
                }
            });

            Runner.Test("language: scenario - Chinese Windows, user switches to English and back", () =>
            {
                L.Lang system = L.FromCulture("zh");
                Runner.Equal(L.Lang.Chinese, L.Resolve(new Settings().Language, system), "fresh install");
                Runner.Equal(L.Lang.English, L.Resolve(2, system), "after picking English");
                Runner.Equal(L.Lang.Chinese, L.Resolve(0, system), "back to Windows language");
            });

            Runner.Test("language: text and percent follow the selected language", () => WithLanguage(() =>
            {
                L.Apply(2);
                Runner.Equal(L.Lang.English, L.Current, "current");
                Runner.Equal("Exit", L.T("Exit", "Çıkış", "退出"), "English text");
                Runner.Equal("85%", L.Pct(85), "English percent");
                L.Apply(1);
                Runner.Equal("Çıkış", L.T("Exit", "Çıkış", "退出"), "Turkish text");
                Runner.Equal("%85", L.Pct(85), "Turkish percent");
                L.Apply(3);
                Runner.Equal("退出", L.T("Exit", "Çıkış", "退出"), "Chinese text");
                Runner.Equal("85%", L.Pct(85), "Chinese percent");
                Runner.Equal("0%", L.Pct(0), "Chinese zero");
            }));

            Runner.Test("language: relative time in Chinese, at every boundary", () => WithLanguage(() =>
            {
                L.Apply(3);
                Runner.Equal("", L.Ago(DateTime.MinValue), "never seen");
                Runner.Equal("刚刚", L.Ago(TimeSpan.Zero), "0 s");
                Runner.Equal("刚刚", L.Ago(TimeSpan.FromSeconds(59)), "59 s");
                Runner.Equal("1 分钟前", L.Ago(TimeSpan.FromMinutes(1)), "1 min");
                Runner.Equal("59 分钟前", L.Ago(TimeSpan.FromSeconds(3599)), "59 min 59 s");
                Runner.Equal("1 小时前", L.Ago(TimeSpan.FromHours(1)), "1 h");
                Runner.Equal("23 小时前", L.Ago(TimeSpan.FromMinutes(24 * 60 - 1)), "23 h 59 min");
                Runner.Equal("昨天", L.Ago(TimeSpan.FromHours(24)), "24 h");
                Runner.Equal("昨天", L.Ago(TimeSpan.FromHours(47)), "47 h");
                Runner.Equal("2 天前", L.Ago(TimeSpan.FromHours(48)), "48 h");
                Runner.Equal("30 天前", L.Ago(TimeSpan.FromDays(30.5)), "30.5 days");
            }));

            Runner.Test("language: relative time keeps its English and Turkish wording", () => WithLanguage(() =>
            {
                L.Apply(2);
                Runner.Equal("just now", L.Ago(TimeSpan.FromSeconds(5)), "en now");
                Runner.Equal("5 min ago", L.Ago(TimeSpan.FromMinutes(5)), "en min");
                Runner.Equal("3 h ago", L.Ago(TimeSpan.FromHours(3)), "en h");
                Runner.Equal("yesterday", L.Ago(TimeSpan.FromHours(30)), "en yesterday");
                Runner.Equal("4 days ago", L.Ago(TimeSpan.FromDays(4)), "en days");
                L.Apply(1);
                Runner.Equal("az önce", L.Ago(TimeSpan.FromSeconds(5)), "tr now");
                Runner.Equal("5 dk önce", L.Ago(TimeSpan.FromMinutes(5)), "tr min");
                Runner.Equal("dün", L.Ago(TimeSpan.FromHours(30)), "tr yesterday");
            }));
        }

        // L is process-wide: put the language back so the order of the tests does not matter.
        static void WithLanguage(Action body)
        {
            L.Lang before = L.Current;
            try { body(); }
            finally { L.Apply(before == L.Lang.Turkish ? 1 : before == L.Lang.Chinese ? 3 : 2); }
        }
    }
}
