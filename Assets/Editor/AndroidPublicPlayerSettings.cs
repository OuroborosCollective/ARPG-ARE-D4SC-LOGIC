using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using UnityEditor;
using UnityEngine;

namespace AreArpg.Editor
{
    [InitializeOnLoad]
    internal static class AndroidPublicPlayerSettings
    {
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
        private static readonly Regex Passcode = new Regex(
            @"^([ \t]*ps4Passcode:)([^\r\n]*)", RegexOptions.Multiline);
        private static readonly Regex Generated = new Regex(@"^[a-zA-Z0-9]{32}$");
        private static readonly string SettingsPath;
        private static readonly FileSystemWatcher Watcher;
        private static int pending;

        static AndroidPublicPlayerSettings()
        {
            if (AssetDatabase.IsAssetImportWorkerProcess())
                return;

            var folder = Path.Combine(Path.GetDirectoryName(Application.dataPath), "ProjectSettings");
            SettingsPath = Path.Combine(folder, "ProjectSettings.asset");
            Watcher = new FileSystemWatcher(folder, Path.GetFileName(SettingsPath));
            Watcher.NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size;
            Watcher.Changed += (_, __) => RequestCheck();
            Watcher.Created += (_, __) => RequestCheck();
            Watcher.Renamed += (_, __) => RequestCheck();
            Watcher.Error += (_, __) => RequestCheck();
            Watcher.EnableRaisingEvents = true;

            RequestCheck();
            EditorApplication.update += CheckSettings;
            EditorApplication.playModeStateChanged += _ => RequestCheck();
            AssemblyReloadEvents.beforeAssemblyReload += Stop;
            EditorApplication.quitting += Stop;
        }

        private static void RequestCheck()
        {
            Interlocked.Exchange(ref pending, 1);
        }

        private static void Stop()
        {
            Watcher.Dispose();
            RequestCheck();
            CheckSettings();
        }

        private static void CheckSettings()
        {
            if (Interlocked.Exchange(ref pending, 0) == 0 ||
                EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                return;

            string temporary = null;
            try
            {
                // Unity 6 can serialize a new PS4 packaging value when it loads Android settings.
                // Keep the shared file clean and leave the in-memory platform settings to Unity.
                var before = Utf8.GetString(File.ReadAllBytes(SettingsPath));
                var field = Passcode.Match(before);
                if (!field.Success || field.NextMatch().Success || !Generated.IsMatch(field.Groups[2].Value.Trim()))
                    return;

                var value = field.Groups[2];
                var clean = before.Remove(value.Index, value.Length);
                temporary = Path.Combine(Path.GetDirectoryName(SettingsPath), "." + Path.GetRandomFileName());
                File.WriteAllBytes(temporary, Utf8.GetBytes(clean));
                if (!String.Equals(before, Utf8.GetString(File.ReadAllBytes(SettingsPath)), StringComparison.Ordinal))
                {
                    RequestCheck();
                    return;
                }
                File.Replace(temporary, SettingsPath, null);
            }
            catch (IOException)
            {
                // A competing native save or rename owns the file. Read the new contents on the next update.
                RequestCheck();
            }
            finally
            {
                if (temporary != null && File.Exists(temporary))
                    File.Delete(temporary);
            }
        }
    }
}
