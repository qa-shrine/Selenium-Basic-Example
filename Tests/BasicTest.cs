using NUnit.Framework;
using SeleniumBasicExample;

namespace SeleniumBasicExample.Tests;

[TestFixture]
public class BasicTest : BaseTest
{
    [Test]
    public void TestPageTitleContainsPracticeTestAutomation()
    {
        NavigateTo(BaseUrl);
        Assert.That(driver.Title, Does.Contain("Practice Test Automation"));
    }

    [Test]
    public void TestNavigateToLoginPage()
    {
        NavigateTo(BaseUrl + "practice-test-login/");
        Assert.That(driver.Title, Does.Contain("Test Login"));
    }
}
