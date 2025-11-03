using NUnit.Framework;
using OpenQA.Selenium.Support.UI;
using SeleniumBasicExample;

namespace SeleniumBasicExample.Tests;

[TestFixture]
public class LoginTest : BaseTest
{
    private const string LoginUrl = "https://practicetestautomation.com/practice-test-login/";
    private const string ValidUsername = "student";
    private const string ValidPassword = "Password123";

    [Test]
    public void TestSuccessfulLogin()
    {
        NavigateTo(LoginUrl);

        var usernameField = FindElementById("username");
        usernameField.SendKeys(ValidUsername);

        var passwordField = FindElementById("password");
        passwordField.SendKeys(ValidPassword);

        var submitButton = FindElementById("submit");
        submitButton.Click();

        var wait = new WebDriverWait(driver, TimeSpan.FromSeconds(10));
        var successMessage = wait.Until(d => d.FindElement(OpenQA.Selenium.By.ClassName("post-title")));
        Assert.That(successMessage.Text, Does.Contain("Logged In Successfully"));
    }

    [Test]
    public void TestLoginPageDisplaysCorrectly()
    {
        NavigateTo(LoginUrl);

        var usernameField = FindElementById("username");
        var passwordField = FindElementById("password");
        var submitButton = FindElementById("submit");

        Assert.That(usernameField.Displayed, Is.True);
        Assert.That(passwordField.Displayed, Is.True);
        Assert.That(submitButton.Displayed, Is.True);
    }

    [Test]
    public void TestLoginWithInvalidCredentials()
    {
        NavigateTo(LoginUrl);

        var usernameField = FindElementById("username");
        usernameField.SendKeys("invaliduser");

        var passwordField = FindElementById("password");
        passwordField.SendKeys("WrongPassword");

        var submitButton = FindElementById("submit");
        submitButton.Click();

        var wait = new WebDriverWait(driver, TimeSpan.FromSeconds(10));
        wait.Until(d => d.FindElements(OpenQA.Selenium.By.Id("error")).Count > 0 || d.PageSource.Contains("Your username is invalid"));

        var errorElements = driver.FindElements(OpenQA.Selenium.By.Id("error"));
        var pageContains = driver.PageSource.Contains("Your username is invalid");

        if (errorElements.Count > 0)
        {
            Assert.That(errorElements[0].Text, Does.Contain("Your username is invalid").Or.Empty);
        }
        else
        {
            Assert.That(pageContains, Is.True, "Expected page to contain an invalid-credentials message.");
        }
    }
}
