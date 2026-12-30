#if UNITY_EDITOR
using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace CodeProtection.Editor
{
    // One click metadata encryption. At build time this patches Unity's IL2CPP
    // runtime (MetadataLoader.cpp) to AES 256 CTR decrypt global metadata.dat,
    // then restores the engine after the build. The editor install is only touched
    // during a build and always restored (also on editor load, if a build ever
    // crashes mid way), so a failure can never leave the engine broken.
    public sealed class MetadataNativePatcher : IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        public int callbackOrder { get { return 0; } }

        // Set true by the pre build step when the runtime was patched. Read by
        // MetadataBuildPostProcessor to decide whether to encrypt the output file.
        public static bool PatchAppliedThisBuild = false;

        const string Begin = "CODEPROTECTION_AES_BEGIN";
        const string LoadSig = "void* il2cpp::vm::MetadataLoader::LoadMetadataFile(const char* fileName)";
        const string UnloadSig = "void il2cpp::vm::MetadataLoader::UnloadMetadataFile(void* fileBuffer)";

        static string LoaderPath()
        {
            return Path.Combine(EditorApplication.applicationContentsPath, "il2cpp", "libil2cpp", "vm", "MetadataLoader.cpp");
        }
        static string BackupPath() { return LoaderPath() + ".cpbak"; }

        [InitializeOnLoadMethod]
        static void SafetyRestore()
        {
            try { if (File.Exists(BackupPath())) Restore(); } catch { }
        }

        public void OnPreprocessBuild(BuildReport report)
        {
            PatchAppliedThisBuild = false;
            var s = ProtectionSettingsEditor.GetOrCreate();
            if (s == null || !s.encryptMetadata) return;

            var target = report.summary.platform;
            var backend = PlayerSettings.GetScriptingBackend(BuildPipeline.GetBuildTargetGroup(target));
            if (backend != ScriptingImplementation.IL2CPP) return;
            if (!Supported(target)) { Debug.LogWarning("[CodeProtection] Metadata encryption is not supported for " + target + "; skipped."); return; }

            try
            {
                if (File.Exists(BackupPath())) Restore();
                if (string.IsNullOrEmpty(s.metadataKeyB64)) ProtectionSettingsEditor.EnsureMarkers(s);
                byte[] key = Convert.FromBase64String(s.metadataKeyB64);
                Patch(key);
                PatchAppliedThisBuild = true;
                Debug.Log("[CodeProtection] IL2CPP runtime patched for AES-256 metadata decryption.");
            }
            catch (Exception e)
            {
                Debug.LogError("[CodeProtection] Could not patch the IL2CPP runtime: " + e.Message +
                               ". Metadata will NOT be encrypted so the build stays bootable.");
                try { if (File.Exists(BackupPath())) Restore(); } catch { }
                PatchAppliedThisBuild = false;
            }
        }

        public void OnPostprocessBuild(BuildReport report)
        {
            try { if (File.Exists(BackupPath())) Restore(); }
            catch (Exception e) { Debug.LogError("[CodeProtection] Could not restore the IL2CPP runtime: " + e.Message + ". Restore it manually from " + BackupPath()); }
        }

        static bool Supported(BuildTarget t)
        {
            return t == BuildTarget.StandaloneWindows || t == BuildTarget.StandaloneWindows64 ||
                   t == BuildTarget.StandaloneLinux64 || t == BuildTarget.StandaloneOSX || t == BuildTarget.iOS;
        }

        static string NativeDir()
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string rel = (ProtectionSettingsEditor.PackageRoot() + "/Native").Replace('/', Path.DirectorySeparatorChar);
            return Path.Combine(projectRoot, rel);
        }

        static void Patch(byte[] key)
        {
            string loaderPath = LoaderPath();
            if (!File.Exists(loaderPath)) throw new Exception("MetadataLoader.cpp not found at " + loaderPath);

            string text = File.ReadAllText(loaderPath).Replace("\r\n", "\n");
            if (text.Contains(Begin)) return;

            string nd = NativeDir();
            string aes = File.ReadAllText(Path.Combine(nd, "cp_metadata_aes.txt")).Replace("\r\n", "\n");
            string newLoad = File.ReadAllText(Path.Combine(nd, "cp_load_func.txt")).Replace("\r\n", "\n");
            string newUnload = File.ReadAllText(Path.Combine(nd, "cp_unload_func.txt")).Replace("\r\n", "\n");

            aes = aes.Replace("__CP_KEY_BLOCK__", GenerateKeyBlock(key));

            text = ReplaceFunction(text, UnloadSig, newUnload, "UnloadMetadataFile");
            text = ReplaceFunction(text, LoadSig, aes + "\n\n" + newLoad, "LoadMetadataFile");

            File.Copy(loaderPath, BackupPath(), true);
            File.WriteAllText(loaderPath, text);
        }

        public static string GenerateKeyBlock(byte[] key)
        {
            int seed = 17;
            foreach (byte bb in key) seed = seed * 31 + bb;
            var rng = new System.Random(seed);

            var sizes = new System.Collections.Generic.List<int>();
            int remaining = key.Length;
            int parts = rng.Next(3, 6);
            for (int i = 0; i < parts - 1; i++)
            {
                int maxTake = remaining - (parts - 1 - i) * 4;
                if (maxTake < 4) maxTake = 4;
                int take = rng.Next(4, maxTake + 1);
                sizes.Add(take);
                remaining -= take;
            }
            sizes.Add(remaining);

            var used = new System.Collections.Generic.HashSet<string>();
            var items = new System.Collections.Generic.List<string[]>();
            var realOrder = new System.Collections.Generic.List<string>();
            var realLens = new System.Collections.Generic.List<int>();
            var realMasks = new System.Collections.Generic.List<int>();
            var recon = new byte[key.Length];
            int rp = 0;
            int off = 0;
            foreach (int sz in sizes)
            {
                string nm; do { nm = Ident(rng, rng.Next(3, 7)); } while (!used.Add(nm));
                int mask = rng.Next(1, 256);
                var bytes = new StringBuilder();
                for (int i = 0; i < sz; i++)
                {
                    byte stored = (byte)(key[off + i] ^ mask);
                    if (i > 0) bytes.Append(", ");
                    bytes.Append("0x").Append(stored.ToString("x2"));
                    recon[rp++] = (byte)(stored ^ mask);
                }
                off += sz;
                items.Add(new string[] { nm, "static const uint8_t " + nm + "[" + sz + "] = { " + bytes + " };" });
                realOrder.Add(nm); realLens.Add(sz); realMasks.Add(mask);
            }
            for (int i = 0; i < key.Length; i++)
                if (recon[i] != key[i]) throw new Exception("CodeProtection: metadata key block self check failed");

            int decoys = rng.Next(3, 7);
            for (int d = 0; d < decoys; d++)
            {
                string nm; do { nm = Ident(rng, rng.Next(3, 7)); } while (!used.Add(nm));
                int sz = rng.Next(16, 41);
                var bytes = new StringBuilder();
                for (int i = 0; i < sz; i++) { if (i > 0) bytes.Append(", "); bytes.Append("0x").Append(((byte)rng.Next(0, 256)).ToString("x2")); }
                items.Add(new string[] { nm, "static const uint8_t " + nm + "[" + sz + "] = { " + bytes + " };" });
            }

            for (int i = items.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); var tmp = items[i]; items[i] = items[j]; items[j] = tmp; }

            var g = new StringBuilder();
            foreach (var it in items) g.Append(it[1]).Append("\n");
            g.Append("static volatile uint32_t cp_sink;\n");
            g.Append("static void cp_build_key(uint8_t* out, size_t salt)\n{\n");
            g.Append("    uint32_t noise = (uint32_t)salt;\n");
            foreach (var it in items) g.Append("    for (int i = 0; i < (int)sizeof(" + it[0] + "); i++) noise ^= " + it[0] + "[i];\n");
            g.Append("    int p = 0;\n");
            for (int i = 0; i < realOrder.Count; i++)
                g.Append("    for (int i = 0; i < " + realLens[i] + "; i++) out[p++] = (uint8_t)(" + realOrder[i] + "[i] ^ 0x" + realMasks[i].ToString("x2") + ");\n");
            g.Append("    cp_sink = noise;\n");
            g.Append("}\n");
            return g.ToString();
        }

        static string Ident(System.Random rng, int len)
        {
            const string first = "abcdefghijklmnopqrstuvwxyz";
            const string rest = "abcdefghijklmnopqrstuvwxyz0123456789";
            var buf = new char[len];
            buf[0] = first[rng.Next(first.Length)];
            for (int i = 1; i < len; i++) buf[i] = rest[rng.Next(rest.Length)];
            return new string(buf);
        }

        static string ReplaceFunction(string text, string signature, string replacement, string label)
        {
            int sig = text.IndexOf(signature, StringComparison.Ordinal);
            if (sig < 0) throw new Exception(label + " signature not found (unsupported Unity/IL2CPP version)");
            int brace = text.IndexOf('{', sig);
            if (brace < 0) throw new Exception(label + " opening brace not found");
            int depth = 0; int i = brace;
            for (; i < text.Length; i++)
            {
                if (text[i] == '{') depth++;
                else if (text[i] == '}') { depth--; if (depth == 0) { i++; break; } }
            }
            if (depth != 0) throw new Exception(label + " unbalanced braces");
            return text.Substring(0, sig) + replacement + text.Substring(i);
        }

        static void Restore()
        {
            string loaderPath = LoaderPath();
            string backup = BackupPath();
            if (File.Exists(backup))
            {
                File.Copy(backup, loaderPath, true);
                File.Delete(backup);
            }
        }
    }
}
#endif
