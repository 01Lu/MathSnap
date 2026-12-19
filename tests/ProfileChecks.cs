using System;
using System.IO;
using System.Linq;
using System.Text;

namespace MathSnap
{
    internal static class ProfileChecks
    {
        private static bool Rejects(ModelProfile item)
        {
            try { Profiles.Validate(item); return false; }
            catch (ArgumentException) { return true; }
            catch (InvalidOperationException) { return true; }
            catch (FormatException) { return true; }
        }

        internal static void Run(Action<bool, string> assert, string testDir)
        {
            string path = Path.Combine(testDir, Guid.NewGuid().ToString("N") + ".test-profiles");
            var store = new Profiles(path);
            assert(!File.Exists(path) && store.Items.Count == 1 && store.Current.Model == "deepseek-flash"
                && store.Current.Key == "" && store.Current.Prompt.Contains("[UNCERTAIN]"), "empty provider setup");
            assert(Rejects(store.Current), "missing remote key");
            var custom = store.Current.Clone();
            custom.Key = "TEST_ONLY_" + Guid.NewGuid().ToString("N");
            custom.Model = "deepseek-v4-pro";
            assert(Rejects(custom), "DeepSeek text-only model rejected");
            custom.Name = "自定义·测试";
            custom.Model = "vision-test";
            custom.BaseUrl = "https://example.invalid/v1";
            Profiles.Validate(custom);
            var local = custom.Clone();
            local.BaseUrl = "http://127.0.0.1:8123/v1";
            local.Key = "";
            Profiles.Validate(local);
            assert(!Rejects(local) && store.Current.Key == "", "local keyless and isolated profile edits");
            local.BaseUrl = "https://localhost.example.invalid/v1";
            assert(Rejects(local), "loopback lookalike requires a key");
            local.Key = "bad\r\nheader";
            assert(Rejects(local), "invalid key characters");
            store.Items.Add(custom);
            store.Selected = 1;
            store.Save();
            byte[] first = File.ReadAllBytes(path);
            string raw = Encoding.UTF8.GetString(first);
            assert(!raw.Contains(custom.Key) && !raw.Contains(custom.Model) && !raw.Contains("example.invalid"),
                "no plaintext profile fields on disk");
            var reloaded = new Profiles(path);
            assert(reloaded.Warning == "" && reloaded.Items.Count == 2 && reloaded.Selected == 1 &&
                reloaded.Current.Key == custom.Key && reloaded.Current.Name == custom.Name &&
                reloaded.Current.Prompt == custom.Prompt, "DPAPI multi-provider roundtrip");
            reloaded.Current.Prompt = "多行公式\n只输出 TeX";
            reloaded.Save();
            assert(new Profiles(path).Current.Prompt == reloaded.Current.Prompt, "atomic profile replacement");
            bool refused = false;
            try { store.Save(); } catch (InvalidOperationException) { refused = true; }
            assert(refused && !Directory.EnumerateFiles(testDir, Path.GetFileName(path) + ".*.tmp").Any(),
                "stale writer refused, temporary file removed");
            File.WriteAllBytes(path, new byte[] { 1, 2, 3 });
            var broken = new Profiles(path);
            refused = false;
            try { broken.Save(); } catch (InvalidOperationException) { refused = true; }
            assert(refused && broken.Warning.Length > 0 && broken.Current.Key == "" &&
                File.ReadAllBytes(path).SequenceEqual(new byte[] { 1, 2, 3 }), "corrupt profile preserved");
        }
    }
}
