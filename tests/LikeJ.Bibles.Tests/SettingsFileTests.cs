using LikeJ.Bibles.Core;

namespace LikeJ.Bibles.Tests;

public class SettingsFileTests
{
    private static string TempFile() =>
        Path.Combine(Path.GetTempPath(), $"likej-settings-{Guid.NewGuid():N}.json");

    [Fact]
    public void Saves_and_loads_the_reading_state()
    {
        var file = TempFile();
        try
        {
            var settings = new AppSettings
            {
                Reference = "創世記 23",
                LeftVersion = "tcv2019",
                RightVersion = "rcuv",
                IsComparing = false,
                Width = 1200,
                Height = 800,
                Left = 40,
                Top = 60,
                Maximized = false,
            };

            SettingsFile.Save(settings, file);

            Assert.Equal(settings, SettingsFile.Load(file));
        }
        finally
        {
            if (File.Exists(file)) File.Delete(file);
        }
    }

    [Fact]
    public void Saves_and_loads_reading_preferences()
    {
        var file = TempFile();
        try
        {
            var settings = new AppSettings
            {
                Mode = "free",
                RightReference = "詩篇 23",
                FontSize = 21,
                FontFamily = "kai",
            };

            SettingsFile.Save(settings, file);

            Assert.Equal(settings, SettingsFile.Load(file));
        }
        finally
        {
            if (File.Exists(file)) File.Delete(file);
        }
    }

    [Fact]
    public void Saves_and_loads_open_tabs()
    {
        var file = TempFile();
        try
        {
            var settings = new AppSettings
            {
                Tabs =
                [
                    new TabSettings("創世記 1:1–5", "ttvhl2021", "rcuv", "compare", null),
                    new TabSettings("詩篇 23", "rcuv", "tghg", "free", "約伯記 37"),
                ],
                ActiveTab = 1,
            };

            SettingsFile.Save(settings, file);
            var loaded = SettingsFile.Load(file);

            Assert.Equal(2, loaded.Tabs?.Count);
            Assert.Equal("創世記 1:1–5", loaded.Tabs![0].Reference);
            Assert.Null(loaded.Tabs[0].RightReference);
            Assert.Equal("詩篇 23", loaded.Tabs[1].Reference);
            Assert.Equal("tghg", loaded.Tabs[1].RightVersion);
            Assert.Equal("free", loaded.Tabs[1].Mode);
            Assert.Equal("約伯記 37", loaded.Tabs[1].RightReference);
            Assert.Equal(1, loaded.ActiveTab);
        }
        finally
        {
            if (File.Exists(file)) File.Delete(file);
        }
    }

    [Fact]
    public void Missing_file_falls_back_to_defaults()
    {
        var loaded = SettingsFile.Load(TempFile());

        Assert.Equal(new AppSettings(), loaded);
    }

    [Fact]
    public void Broken_file_does_not_throw()
    {
        var file = TempFile();
        try
        {
            File.WriteAllText(file, "{ this is not json");

            var loaded = SettingsFile.Load(file);

            Assert.Null(loaded.Reference);
            Assert.Null(loaded.Width);
        }
        finally
        {
            File.Delete(file);
        }
    }
}
