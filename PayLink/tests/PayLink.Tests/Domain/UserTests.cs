using PayLink.Domain.Entities;
using Xunit;

namespace PayLink.Tests.Domain;

public class UserTests
{
    [Fact]
    public void Create_WithValidInputs_SetsDefaultValues()
    {
        var user = new User("  Yosef  ", "  01012345678  ");

        Assert.NotEqual(Guid.Empty, user.Id);
        Assert.Equal("Yosef", user.Name);
        Assert.Equal("01012345678", user.Phone);
        Assert.Equal("Customer", user.Role);
        Assert.Equal("Basic", user.VerificationLevel);
        Assert.False(user.Blocked);
    }

    [Fact]
    public void Create_WithBlankName_Throws() =>
        Assert.Throws<ArgumentException>(() => new User("  ", "123"));

    [Fact]
    public void Create_WithBlankPhone_Throws() =>
        Assert.Throws<ArgumentException>(() => new User("Name", "  "));

    [Fact]
    public void Create_WithBlankRole_Throws() =>
        Assert.Throws<ArgumentException>(() => new User("Name", "123", "  "));

    [Fact]
    public void UpgradeVerification_SetsVerified()
    {
        var user = new User("Name", "123");

        user.UpgradeVerification();

        Assert.Equal("Verified", user.VerificationLevel);
    }

    [Fact]
    public void BlockAndUnblock_ToggleBlockedState()
    {
        var user = new User("Name", "123");

        user.BlockAccount();
        Assert.True(user.Blocked);

        user.UnblockAccount();
        Assert.False(user.Blocked);
    }
}
