using AlienSkies.Rendering;

namespace AlienSkies.Core.Tests;

public class OnlineToursTests
{
    [Theory]
    [InlineData("binary-stars-tour.csv", "Binary stars")]
    [InlineData("TrekPlanets.csv", "Trek planets")]
    [InlineData("white-a-stars-tour.csv", "White A stars")]
    [InlineData("TOI_systems.csv", "TOI systems")]
    [InlineData("example-tour.csv", "Example")]
    public void Titles_ReadNicely(string file, string title) => Assert.Equal(title, OnlineTours.TitleOf(file));

    [Fact]
    public void Listing_KeepsOnlyCsvFiles()
    {
        const string json = """
            [
              {"name":"TrekPlanets.csv","type":"file","download_url":"https://raw.githubusercontent.com/ctdltd/AlienSkies/main/tours/TrekPlanets.csv"},
              {"name":"README.md","type":"file","download_url":"https://raw.githubusercontent.com/x/README.md"},
              {"name":"old","type":"dir","download_url":null},
              {"name":"evil.csv","type":"file","download_url":"http://example.com/evil.csv"}
            ]
            """;
        var tours = OnlineTours.ParseListing(json);
        Assert.Equal(["TrekPlanets.csv"], tours.Select(t => t.FileName));
        Assert.False(tours[0].IsDownloaded);
    }

    [Fact]
    public void Merge_MarksDownloadedAndKeepsLocalOnlyOnes()
    {
        var folder = Directory.CreateTempSubdirectory("tours").FullName;
        try
        {
            File.WriteAllText(Path.Combine(folder, "red-dwarfs-tour.csv"), "star\nProxima Centauri\n");
            File.WriteAllText(Path.Combine(folder, "my-own.csv"), "star\nVega\n");
            var remote = new[]
            {
                new OnlineTour("red-dwarfs-tour.csv", "https://example.com/a.csv", null),
                new OnlineTour("binary-stars-tour.csv", "https://example.com/b.csv", null),
            };
            var merged = OnlineTours.Merge(remote, folder);
            Assert.Equal(["Binary stars", "My own", "Red dwarfs"], merged.Select(t => t.Title));
            Assert.False(merged[0].IsDownloaded);
            Assert.Null(merged[1].DownloadUrl);
            Assert.Equal(Path.Combine(folder, "red-dwarfs-tour.csv"), merged[2].LocalPath);
        }
        finally { Directory.Delete(folder, true); }
    }

    [Theory]
    [InlineData("../../evil.csv", "evil.csv")]
    [InlineData("..\\x\\a.csv", "a.csv")]
    [InlineData("a:b.csv", "a_b.csv")]
    [InlineData("..", "tour.csv")]
    public void SafeFileName_StaysInTheFolder(string name, string safe) => Assert.Equal(safe, OnlineTours.SafeFileName(name));
}
