using AfsBench.Core.Social;

namespace AfsBench.Core.Tests.Social;

public sealed class SocialLinksTests
{
    [Fact]
    public void SocialLinks_SoOsTres()
    {
        Assert.Equal(
            [
                ("Twitch", "Icon.twitch", "https://www.twitch.tv/afslucas"),
                ("YouTube", "Icon.youtube", "https://www.youtube.com/c/@aflucas"),
                ("TikTok", "Icon.tiktok", "https://www.tiktok.com/@afslucas"),
            ],
            SocialLinks.All.Select(l => (l.Name, l.IconKey, l.Url.OriginalString)));
        Assert.All(SocialLinks.All, l => Assert.True(SocialLinks.IsAllowed(l.Url)));
    }

    [Fact]
    public void SocialLinks_HttpNaoPassa()
    {
        Assert.False(SocialLinks.IsAllowed(new Uri("http://www.twitch.tv/afslucas")));
        Assert.False(SocialLinks.IsAllowed(new Uri("http://www.youtube.com/c/@aflucas")));
    }

    [Fact]
    public void SocialLinks_OutroSiteNaoPassa()
    {
        Assert.False(SocialLinks.IsAllowed(new Uri("https://www.twitch.tv/outra-pessoa")));
        Assert.False(SocialLinks.IsAllowed(new Uri("https://exemplo.com/@afslucas")));
        Assert.False(SocialLinks.IsAllowed(new Uri("https://www.tiktok.com/@afslucas?x=1")));
        Assert.False(SocialLinks.IsAllowed(new Uri("https://www.tiktok.com.exemplo.com/@afslucas")));
        Assert.False(SocialLinks.IsAllowed(new Uri("https://user@www.twitch.tv/afslucas")));
        Assert.False(SocialLinks.IsAllowed(new Uri("file:///C:/Windows/notepad.exe")));
        Assert.False(SocialLinks.IsAllowed(null));
        Assert.Null(SocialLinks.Find("Outra"));
        Assert.Equal("https://www.twitch.tv/afslucas", SocialLinks.Find("Twitch")?.OriginalString);
    }
}
