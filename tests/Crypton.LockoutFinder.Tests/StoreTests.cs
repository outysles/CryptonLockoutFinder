using System.Security;
using Crypton.LockoutFinder.Core;
using Xunit;

namespace Crypton.LockoutFinder.Tests;

public class StoreTests
{
    [Fact]
    public void Settings_roundtrip()
    {
        var dir = Path.Combine(Path.GetTempPath(), "crypton-lf-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new SettingsStore(dir);
            store.Save(new AppSettings
            {
                LookbackHours = 48,
                Servers =
                [
                    new AdServer { Host = "dc01.ornek.local", DisplayName = "DC1", Enabled = true },
                    new AdServer { Host = "dc02.ornek.local", DisplayName = "DC2", Enabled = false },
                ],
            });
            var loaded = store.Load();
            Assert.Equal(48, loaded.LookbackHours);
            Assert.Equal(2, loaded.Servers.Count);
            Assert.Equal("dc01.ornek.local", loaded.Servers[0].Host);
            Assert.False(loaded.Servers[1].Enabled);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void Credential_roundtrip_and_delete()
    {
        var dir = Path.Combine(Path.GetTempPath(), "crypton-lf-cred-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new CredentialStore(dir);
            var pwd = new SecureString();
            foreach (var c in "TestP@ss1") pwd.AppendChar(c);
            pwd.MakeReadOnly();
            store.Save(@"ORNEK\svc_lockout", pwd);
            pwd.Dispose();

            Assert.True(store.Exists);
            Assert.Equal(@"ORNEK\svc_lockout", store.LoadUserName());
            using (var c = store.Load())
            {
                Assert.NotNull(c);
                Assert.Equal(@"ORNEK\svc_lockout", c!.UserName);
                Assert.Equal(9, c.Password.Length);
            }

            store.Save(@"ORNEK\svc_lockout", null); // parola koru
            Assert.Equal(@"ORNEK\svc_lockout", store.LoadUserName());

            store.Delete();
            Assert.False(store.Exists);
            Assert.Null(store.Load());
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void CredHelper_splits_domain_user()
    {
        Assert.Equal(("ORNEK", "alice"), CredHelper.SplitUser(@"ORNEK\alice"));
        Assert.Equal(("ornek.local", "alice"), CredHelper.SplitUser("alice@ornek.local"));
        Assert.Equal(("", "alice"), CredHelper.SplitUser("alice"));
    }

    [Fact]
    public void Export_csv_escapes_formula()
    {
        var dir = Path.Combine(Path.GetTempPath(), "crypton-lf-exp-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "t.csv");
            Export.WriteCsv(new ScanResult
            {
                Events =
                [
                    new LockoutEvent
                    {
                        TimeUtc = new DateTime(2024, 1, 2, 3, 4, 5, DateTimeKind.Utc),
                        Account = "=cmd",
                        AccountDomain = "ORNEK",
                        CallerComputer = "WS01",
                        DomainController = "dc01",
                    },
                ],
            }, path);
            var text = File.ReadAllText(path);
            Assert.Contains("'=cmd", text);
            Assert.Contains("WS01", text);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }
}
