#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace AshenCrypt.Arbeitsstand.Editor
{
    // Only the licensed, interactive Ashen project exports its own Package Manager result.
    [InitializeOnLoad]
    internal static class AshenOwnedPackages
    {
        const string Project = "/var/lib/unityarpg/workspaces/are-arpg-village-palisade-clean-native-20261116";
        const string ProjectGuid = "2794d92efbfd9710793d8d076ea0eaa1";
        const string CloudGuid = "d9864ac0-bb6b-4ef1-ac73-8878b6990373";
        const string Output = "/var/lib/unityarpg/.local/share/are-arpg/arbeitsstand-myassets/myassets-live.json";
        const string LastAttempt = "Ashen.Arbeitsstand.MyAssets.AllScopes.LastAttempt";
        const string Coverage = "unfiltered+hidden+deprecated";
        const string InternalNamespace = "UnityEditor.PackageManager.UI.Internal.";
        const int PageSize = 100;
        const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        static Inquiry active;
        static double nextCheck;
        const string RetryKey = "Ashen.Arbeitsstand.MyAssets.ScopedPurchases.RetryAfter";

        [Serializable] sealed class Entry { public long productId; public string displayName; }
        [Serializable] sealed class Snapshot
        {
            public string capturedAt; public string coverage; public int[] scopeTotals; public int total; public Entry[] list;
        }

        static AshenOwnedPackages()
        {
            if (Application.isBatchMode || Application.unityVersion != "6000.6.8f1" ||
                Environment.UserName != "unityarpg" || Application.dataPath != Project + "/Assets") return;
            EditorApplication.update += Update;
        }

        static void Update()
        {
            var now = EditorApplication.timeSinceStartup;
            if (now < nextCheck) return;
            nextCheck = now + (active == null ? 30 : 2);
            if (active != null)
            {
                if (now >= active.deadline) active.Fail("Zeitlimit");
                return;
            }
            if (String.IsNullOrWhiteSpace(CloudProjectSettings.userId)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            var utc = DateTime.UtcNow;
            var today = utc.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (SessionState.GetString(LastAttempt, "") == today) return;
            if (long.TryParse(SessionState.GetString(RetryKey, ""), out var retry) && DateTime.UtcNow.Ticks < retry) return;
            try
            {
                if (HasCurrentCoverage(utc))
                {
                    SessionState.SetString(LastAttempt, today);
                    return;
                }
                var identifiers = File.ReadLines(Project + "/ProjectSettings/ProjectSettings.asset").Select(s => s.Trim()).ToArray();
                if (!identifiers.Contains("productGUID: " + ProjectGuid) || !identifiers.Contains("cloudProjectId: " + CloudGuid)) return;
                SessionState.SetString(RetryKey, utc.AddHours(1).Ticks.ToString(CultureInfo.InvariantCulture));
                active = new Inquiry();
                active.Begin();
            }
            catch (Exception error)
            {
                active = null;
                Debug.LogWarning("Arbeitsstand: My-Assets-Abgleich zurückgestellt (" + error.GetBaseException().GetType().Name + ").");
            }
        }

        static bool HasCurrentCoverage(DateTime utc)
        {
            if (!File.Exists(Output) || File.GetLastWriteTimeUtc(Output).Date < utc.Date) return false;
            try { return JsonUtility.FromJson<Snapshot>(File.ReadAllText(Output))?.coverage == Coverage; }
            catch (ArgumentException) { return false; }
        }

        static Type Internal(string name) => typeof(EditorApplication).Assembly.GetType(InternalNamespace + name, true);
        static object Field(object instance, string name) => instance.GetType().GetField(name, Members).GetValue(instance);
        static object Property(object instance, string name) => instance.GetType().GetProperty(name, Members).GetValue(instance);

        sealed class Inquiry
        {
            readonly SortedDictionary<long, Entry> entries = new SortedDictionary<long, Entry>();
            readonly HashSet<long> currentIds = new HashSet<long>();
            static readonly string[] Scopes = { "None", "Hidden", "Deprecated" };
            readonly int[] scopeTotals = new int[Scopes.Length];
            int scope;
            string signedInUser;
            readonly object[] dependencies = new object[3];
            object pageOperation;
            long expected = -1;
            public double deadline;
            string validation = "Abfrage";

            public void Begin()
            {
                signedInUser = CloudProjectSettings.userId;
                var type = Internal("ServicesContainer");
                var container = type.GetProperty("instance", BindingFlags.Static | BindingFlags.Public |
                    BindingFlags.NonPublic | BindingFlags.FlattenHierarchy).GetValue(null);
                var method = type.GetMethods(Members).Single(m => m.Name == "Resolve" && m.IsGenericMethodDefinition &&
                    m.GetGenericArguments().Length == 1 && m.GetParameters().Length == 0);
                string[] services = { "IUnityConnectProxy", "IAssetStoreRestAPI", "IAssetStoreCache" };
                for (int index = 0; index < services.Length; index++)
                    dependencies[index] = method.MakeGenericMethod(Internal(services[index])).Invoke(container, null);
                RequestPage();
            }

            void RequestPage()
            {
                // A private operation avoids changing the active My Assets window's filter or cancelling its query.
                var query = Activator.CreateInstance(Internal("PurchasesQueryArgs"), Members, null,
                    new object[] { currentIds.Count, PageSize, "", null }, CultureInfo.InvariantCulture);
                if (scope != 0)
                {
                    var status = Enum.Parse(Internal("PageFilterStatus"), Scopes[scope]);
                    query.GetType().GetMethod("UpdateStatus", Members).Invoke(query, new[] { status });
                }
                CheckQuery(query, currentIds.Count);
                var type = Internal("AssetStoreListOperation");
                pageOperation = Activator.CreateInstance(type, Members, null, dependencies, CultureInfo.InvariantCulture);
                var success = type.GetEvent("onOperationSuccess", Members);
                var error = type.GetEvent("onOperationError", Members);
                success.GetAddMethod(true).Invoke(pageOperation, new object[] { Delegate.CreateDelegate(success.EventHandlerType, this, GetType().GetMethod(nameof(Success), Members)) });
                error.GetAddMethod(true).Invoke(pageOperation, new object[] { Delegate.CreateDelegate(error.EventHandlerType, this, GetType().GetMethod(nameof(Error), Members)) });
                deadline = EditorApplication.timeSinceStartup + 120;
                type.GetMethod("Start", Members).Invoke(pageOperation, new[] { query });
            }

            void CheckQuery(object query, int offset)
            {
                validation = "Filter und Seitenbereich";
                if (string.IsNullOrWhiteSpace(signedInUser) || CloudProjectSettings.userId != signedInUser)
                    throw new InvalidOperationException("Account geändert");
                var ids = Field(query, "productIds") as Array;
                // Unity's purchase JSON omits the optional isHidden flag for some hidden rows.
                // Verify the actual outgoing status parameter and the account's complete page totals.
                var wanted = scope == 0 ? "" : "&status=" + Scopes[scope].ToLowerInvariant();
                var actual = query.ToString().Split('&').Where(p => p.StartsWith("status=", StringComparison.Ordinal));
                if (String.Concat(actual.Select(p => "&" + p)) != wanted) throw new InvalidDataException();
                if ((bool)Property(query, "isFilterSet") != (scope != 0) || Property(query, "status").ToString() != Scopes[scope] ||
                    !string.IsNullOrEmpty((string)Field(query, "searchText")) ||
                    (ids != null && ids.Length != 0) || Convert.ToInt64(Field(query, "startIndex"), CultureInfo.InvariantCulture) != offset ||
                    Convert.ToInt64(Field(query, "limit"), CultureInfo.InvariantCulture) != PageSize) throw new InvalidDataException();
            }

            void Success(object operation)
            {
                if (active != this || operation != pageOperation) return;
                try
                {
                    var result = Property(operation, "result");
                    int offset = currentIds.Count;
                    CheckQuery(Field(result, "queryArgs"), offset);
                    validation = "Gesamtzahl";
                    var total = Convert.ToInt64(Field(result, "total"), CultureInfo.InvariantCulture);
                    if (total < 0 || total > int.MaxValue || (expected >= 0 && expected != total)) throw new InvalidDataException();
                    expected = total;
                    foreach (var row in (IEnumerable)Field(result, "list"))
                    {
                        var id = Convert.ToInt64(Field(row, "productId"), CultureInfo.InvariantCulture);
                        var name = (string)Field(row, "displayName");
                        validation = "ID, Name oder doppelte ID";
                        if (id <= 0 || string.IsNullOrWhiteSpace(name) || !currentIds.Add(id)) throw new InvalidDataException();
                        validation = "Produktname zwischen Abfragen";
                        if (entries.TryGetValue(id, out var existing) && existing.displayName != name) throw new InvalidDataException();
                        entries[id] = new Entry { productId = id, displayName = name };
                    }
                    validation = "Seitenlänge";
                    if (currentIds.Count - offset != Math.Min((long)PageSize, total - offset)) throw new InvalidDataException();
                    if (currentIds.Count == total)
                    {
                        scopeTotals[scope] = currentIds.Count;
                        if (++scope == Scopes.Length)
                        {
                            Publish();
                            SessionState.SetString(LastAttempt, DateTime.UtcNow.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture));
                            active = null;
                            return;
                        }
                        expected = -1;
                        currentIds.Clear();
                    }
                    pageOperation = null;
                    EditorApplication.delayCall += NextPage;
                }
                catch (Exception error) { Fail(error.GetBaseException().GetType().Name); }
            }

            void NextPage()
            {
                if (active != this) return;
                try { RequestPage(); }
                catch (Exception error) { Fail(error.GetBaseException().GetType().Name); }
            }

            void Error(object operation, object error)
            {
                if (active == this && operation == pageOperation) Fail("Package Manager meldet einen Fehler");
            }

            public void Fail(string reason)
            {
                active = null;
                Debug.LogWarning("Arbeitsstand: My-Assets-Liste wurde nicht ersetzt (" + reason + ", " +
                    Scopes[Math.Min(scope, Scopes.Length - 1)] + ", " + validation + ", Einträge " +
                    currentIds.Count + ", erwartet " + expected + ").");
            }

            void Publish()
            {
                var snapshot = new Snapshot { capturedAt = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture),
                    coverage = Coverage, scopeTotals = scopeTotals, total = entries.Count, list = entries.Values.ToArray() };
                Directory.CreateDirectory(Path.GetDirectoryName(Output));
                var staging = Output + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    using (var file = new FileStream(staging, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        var bytes = new UTF8Encoding(false).GetBytes(JsonUtility.ToJson(snapshot));
                        file.Write(bytes, 0, bytes.Length);
                        file.Flush(true);
                    }
                    if (File.Exists(Output)) File.Replace(staging, Output, null);
                    else File.Move(staging, Output);
                }
                finally { if (File.Exists(staging)) File.Delete(staging); }
            }
        }
    }
}
#endif
