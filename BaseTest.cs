using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;

namespace SeleniumBasicExample;

[TestFixture]
public class BaseTest
{
    protected IWebDriver driver = null!;
    protected const string BaseUrl = "https://practicetestautomation.com/";
    protected const int ImplicitWaitSeconds = 10;

    [SetUp]
        public void SetUp()
    {
        // Ensure we have a ChromeDriver matching the installed Chrome browser and use it.
        // The downloader is async with retries; call synchronously here for simplicity.
        var driverDirectory = EnsureMatchingChromeDriverAsync().GetAwaiter().GetResult();

        var options = new ChromeOptions();
        ChromeDriverService service = string.IsNullOrEmpty(driverDirectory)
            ? ChromeDriverService.CreateDefaultService()
            : ChromeDriverService.CreateDefaultService(driverDirectory);

        // Reduce noise: suppress initial diagnostic information and write verbose logs to cache
        try
        {
            service.SuppressInitialDiagnosticInformation = true;
            service.EnableVerboseLogging = false;
            var cacheRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".cache", "chromedriver");
            Directory.CreateDirectory(cacheRoot);
            service.LogPath = Path.Combine(cacheRoot, "chromedriver-service.log");
            // Hide the driver process window on Windows and avoid showing the driver's console output
            try { service.HideCommandPromptWindow = true; } catch { }
        }
        catch { }

        // Create the driver while temporarily silencing console output to suppress
        // transient "Connection refused" messages printed during driver startup.
        var originalOut = Console.Out;
        var originalErr = Console.Error;
        try
        {
            Console.SetOut(TextWriter.Null);
            Console.SetError(TextWriter.Null);
            driver = new ChromeDriver(service, options);
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalErr);
        }

        // Set implicit wait
        driver.Manage().Timeouts().ImplicitWait = TimeSpan.FromSeconds(ImplicitWaitSeconds);

        // Maximize window
        driver.Manage().Window.Maximize();
    }

    [TearDown]
    public void TearDown()
    {
        // Close and dispose of the WebDriver
        if (driver != null)
        {
            driver.Quit();
            driver.Dispose();
        }
    }

    /// <summary>
    /// Helper method to navigate to a URL
    /// </summary>
    protected void NavigateTo(string url)
    {
        driver.Navigate().GoToUrl(url);
    }

    /// <summary>
    /// Helper method to find an element by ID
    /// </summary>
    protected IWebElement FindElementById(string id)
    {
        return driver.FindElement(By.Id(id));
    }

    /// <summary>
    /// Helper method to find elements by CSS Selector
    /// </summary>
    protected IWebElement FindElementByCss(string css)
    {
        return driver.FindElement(By.CssSelector(css));
    }

    /// <summary>
    /// Helper method to find elements by XPath
    /// </summary>
    protected IWebElement FindElementByXPath(string xpath)
    {
        return driver.FindElement(By.XPath(xpath));
    }

    // ---------- ChromeDriver helper methods ----------

    /// <summary>
    /// Ensures a ChromeDriver matching the locally installed Chrome browser is available and returns the directory path that contains it.
    /// Downloads into the user's cache (~/.cache/chromedriver) when needed.
    /// </summary>
    private async Task<string> EnsureMatchingChromeDriverAsync()
    {
        // Async implementation with retries and platform detection
        try
        {
            // Detect chrome binary depending on OS
            string chromeBinary;
            if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
            {
                chromeBinary = "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome";
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
            {
                chromeBinary = "/usr/bin/google-chrome"; // common path
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                // Windows common install locations
                var candidates = new[] {
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Google", "Chrome", "Application", "chrome.exe"),
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Google", "Chrome", "Application", "chrome.exe")
                };
                chromeBinary = candidates.FirstOrDefault(File.Exists) ?? string.Empty;
            }
            else
            {
                return string.Empty;
            }

            if (string.IsNullOrEmpty(chromeBinary) || !File.Exists(chromeBinary)) return string.Empty;

            var chromeVersion = GetChromeVersion(chromeBinary);
            if (string.IsNullOrEmpty(chromeVersion)) return string.Empty;

            // Platform token for chrome-for-testing
            string platformToken;
            if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
            {
                platformToken = RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "mac-arm64" : "mac-x64";
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
            {
                platformToken = RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "linux-arm64" : "linux-x64";
            }
            else // Windows
            {
                // chrome-for-testing uses 'win32' artifact for Windows builds
                platformToken = "win32";
            }

            var cacheRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".cache", "chromedriver");
            var driverDir = Path.Combine(cacheRoot, chromeVersion);
            var driverExePath = Path.Combine(driverDir, Environment.OSVersion.Platform == PlatformID.Win32NT ? "chromedriver.exe" : "chromedriver");

            if (File.Exists(driverExePath)) return driverDir;

            Directory.CreateDirectory(driverDir);

            var url = $"https://storage.googleapis.com/chrome-for-testing-public/{chromeVersion}/{platformToken}/chromedriver-{platformToken}.zip";

            var attempts = 3;
            var tmpZip = Path.Combine(Path.GetTempPath(), $"chromedriver-{chromeVersion}-{platformToken}.zip");
            using var http = new HttpClient();

            for (int attempt = 1; attempt <= attempts; attempt++)
            {
                try
                {
                    using var resp = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
                    resp.EnsureSuccessStatusCode();
                    using (var fs = new FileStream(tmpZip, FileMode.Create, FileAccess.Write))
                    {
                        await resp.Content.CopyToAsync(fs);
                    }

                    // Extract
                    var extractTemp = Path.Combine(Path.GetTempPath(), $"chromedriver-extract-{Guid.NewGuid():N}");
                    Directory.CreateDirectory(extractTemp);
                    ZipFile.ExtractToDirectory(tmpZip, extractTemp);

                    var extractedDriver = Directory.GetFiles(extractTemp, "chromedriver*", SearchOption.AllDirectories).FirstOrDefault();
                    if (string.IsNullOrEmpty(extractedDriver)) throw new Exception("chromedriver not found in zip");

                    File.Copy(extractedDriver, driverExePath, overwrite: true);
                    try
                    {
                        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                        {
                            var chmodProc = Process.Start(new ProcessStartInfo("chmod", $"+x \"{driverExePath}\"") { UseShellExecute = false });
                            if (chmodProc != null)
                            {
                                chmodProc.WaitForExit();
                            }
                        }
                    }
                    catch { }

                    try { File.Delete(tmpZip); } catch { }
                    try { Directory.Delete(extractTemp, true); } catch { }

                    return driverDir;
                }
                catch
                {
                    if (attempt == attempts) break;
                    // small backoff
                    Thread.Sleep(1000 * attempt);
                }
            }

            return string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }

    private string? GetChromeVersion(string chromeBinary)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = chromeBinary,
                Arguments = "--version",
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var p = Process.Start(psi);
            if (p == null) return null;
            var output = p.StandardOutput.ReadToEnd();
            p.WaitForExit(2000);

            // Typical output: "Google Chrome 142.0.7444.60"
            if (string.IsNullOrEmpty(output)) return null;
            var parts = output.Trim().Split(' ');
            if (parts.Length >= 3) return parts[2].Trim();
            return null;
        }
        catch
        {
            return null;
        }
    }
}
