using System.IO;
using System.Threading;
using UnityEngine;

namespace CodeProtection
{
    public static class CodeIntegrityVerifier
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        static void Verify()
        {
            try { VerifyInner(); }
            catch (System.Exception e) { Debug.LogWarning("[CodeProtection] integrity verifier error (ignored): " + e.Message); }
        }

        static void VerifyInner()
        {
            if (Application.isEditor) return;

            string manifestPath = Path.Combine(Application.streamingAssetsPath, "Cache",
                                                IntegritySecret.ManifestFileName);
            if (!File.Exists(manifestPath)) return; // feature not enabled for this build

            IntegrityManifest manifest;
            try
            {
                manifest = JsonUtility.FromJson<IntegrityManifest>(File.ReadAllText(manifestPath));
            }
            catch
            {
                // A corrupt or replaced manifest is itself a tamper signal.
                Fail("integrity manifest unreadable", true);
                return;
            }
            if (manifest == null) { Fail("integrity manifest empty", true); return; }

            // 1. The manifest must be signed with our secret.
            if (!manifest.VerifySignature(IntegritySecret.Value))
            {
                Fail("integrity manifest signature mismatch", manifest.quitOnTamper);
                return;
            }

            // 2. Every listed file must still match its recorded hash.
            string root = Application.dataPath;
            foreach (var entry in manifest.entries)
            {
                string full = Path.Combine(root, entry.path.Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(full))
                {
                    Fail("protected file missing: " + entry.path, manifest.quitOnTamper);
                    return;
                }

                string actual = TryHash(full);
                if (actual == null)
                {
                    // A protected file we cannot read is treated as tamper. Holding
                    // a file open to dodge the check is a known bypass, so fail
                    // closed here rather than skipping it. We retry once first so a
                    // brief antivirus or indexer lock does not punish a real player.
                    Fail("protected file unreadable: " + entry.path, manifest.quitOnTamper);
                    return;
                }

                if (actual != entry.hash)
                {
                    Fail("protected file modified: " + entry.path, manifest.quitOnTamper);
                    return;
                }
            }
        }

        static string TryHash(string full)
        {
            for (int attempt = 0; attempt < 2; attempt++)
            {
                try { return IntegrityManifest.Sha256File(full); }
                catch
                {
                    if (attempt == 0) Thread.Sleep(150); // one short retry for a transient lock
                }
            }
            return null;
        }

        static void Fail(string reason, bool quit)
        {
            Debug.LogError("[CodeProtection] Integrity check failed: " + reason);
            if (quit) Application.Quit(1);
        }
    }
}
