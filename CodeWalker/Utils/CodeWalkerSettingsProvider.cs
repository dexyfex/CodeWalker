using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Configuration;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Xml;

namespace CodeWalker
{
    /// <summary>
    /// Stores user settings in a single file under %LocalAppData%\CodeWalker, shared by every CodeWalker exe
    /// and build. The default LocalFileSettingsProvider keys its folder on the exe name and path, so each
    /// build/publish location ended up with its own settings.
    /// </summary>
    public sealed class CodeWalkerSettingsProvider : SettingsProvider, IApplicationSettingsProvider
    {
        public static string SettingsFolder { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CodeWalker");
        public static string SettingsFilePath { get; } = Path.Combine(SettingsFolder, "user.config");

        private const string MutexName = "CodeWalker.UserSettings";

        public override string ApplicationName { get; set; } = "CodeWalker";

        public override void Initialize(string name, NameValueCollection config)
        {
            base.Initialize(string.IsNullOrEmpty(name) ? nameof(CodeWalkerSettingsProvider) : name, config);
        }

        public override SettingsPropertyValueCollection GetPropertyValues(SettingsContext context, SettingsPropertyCollection collection)
        {
            var group = GetGroupName(context);
            Dictionary<string, StoredValue> stored;
            using (new SettingsLock())
            {
                if (!File.Exists(SettingsFilePath))
                {
                    ImportLegacySettings();
                }
                stored = ReadGroup(SettingsFilePath, group);
            }

            var values = new SettingsPropertyValueCollection();
            foreach (SettingsProperty property in collection)
            {
                var value = new SettingsPropertyValue(property);
                if (stored.TryGetValue(property.Name, out var sv))
                {
                    value.SerializedValue = sv.ToSerializedValue(property.SerializeAs);
                }
                value.IsDirty = false;
                values.Add(value);
            }
            return values;
        }

        public override void SetPropertyValues(SettingsContext context, SettingsPropertyValueCollection collection)
        {
            var group = GetGroupName(context);
            using (new SettingsLock())
            {
                //re-read so changes saved by other CodeWalker processes in the meantime aren't lost.
                var doc = LoadOrCreateDocument(SettingsFilePath);
                var groupElement = GetGroupElement(doc, group, true);
                var changed = false;
                foreach (SettingsPropertyValue value in collection)
                {
                    if (!value.IsDirty) continue;
                    SetSetting(doc, groupElement, value);
                    value.IsDirty = false;
                    changed = true;
                }
                if (changed)
                {
                    SaveDocument(doc, SettingsFilePath);
                }
            }
        }

        public void Reset(SettingsContext context)
        {
            var group = GetGroupName(context);
            using (new SettingsLock())
            {
                if (!File.Exists(SettingsFilePath)) return;
                var doc = LoadOrCreateDocument(SettingsFilePath);
                var groupElement = GetGroupElement(doc, group, false);
                if (groupElement == null) return;
                groupElement.ParentNode.RemoveChild(groupElement);
                SaveDocument(doc, SettingsFilePath);
            }
        }

        public void Upgrade(SettingsContext context, SettingsPropertyCollection properties)
        {
            //settings no longer depend on the exe location or version, and legacy settings are imported
            //automatically the first time the settings file is created, so there's nothing to upgrade.
        }

        public SettingsPropertyValue GetPreviousVersion(SettingsContext context, SettingsProperty property)
        {
            var value = new SettingsPropertyValue(property);
            var legacy = FindLegacySettingsFile();
            if ((legacy != null) && ReadGroup(legacy, GetGroupName(context)).TryGetValue(property.Name, out var sv))
            {
                value.SerializedValue = sv.ToSerializedValue(property.SerializeAs);
            }
            value.IsDirty = false;
            return value;
        }



        private static string GetGroupName(SettingsContext context)
        {
            return (context?["GroupName"] as string) ?? "CodeWalker.Properties.Settings";
        }

        private static void ImportLegacySettings()
        {
            var legacy = FindLegacySettingsFile();
            if (legacy == null) return;
            try
            {
                var doc = new XmlDocument();
                doc.Load(legacy);
                if (doc.SelectSingleNode("/configuration/userSettings") == null) return;
                SaveDocument(doc, SettingsFilePath);
                Trace.TraceInformation($"Imported CodeWalker settings from {legacy}");
            }
            catch (Exception ex)
            {
                Trace.TraceError($"Unable to import legacy settings from {legacy}: {ex}");
            }
        }

        /// <summary>
        /// Finds the most recently written user.config created by LocalFileSettingsProvider for any CodeWalker exe.
        /// </summary>
        private static string FindLegacySettingsFile()
        {
            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var roots = new[] { Path.Combine(localAppData, "dexyfex_software"), SettingsFolder };
            try
            {
                return roots
                    .Where(Directory.Exists)
                    .SelectMany(root => Directory.EnumerateDirectories(root, "CodeWalker*"))
                    .Where(dir => dir.Contains("_Url_") || dir.Contains("_Path_") || dir.Contains("_StrongName_"))
                    .SelectMany(dir => Directory.EnumerateFiles(dir, "user.config", SearchOption.AllDirectories))
                    .OrderByDescending(File.GetLastWriteTimeUtc)
                    .FirstOrDefault();
            }
            catch (Exception ex)
            {
                Trace.TraceError($"Unable to search for legacy settings: {ex}");
                return null;
            }
        }

        private static Dictionary<string, StoredValue> ReadGroup(string path, string group)
        {
            var result = new Dictionary<string, StoredValue>();
            if (!File.Exists(path)) return result;
            try
            {
                var doc = new XmlDocument();
                doc.Load(path);
                var groupElement = GetGroupElement(doc, group, false);
                if (groupElement == null) return result;
                foreach (XmlElement setting in groupElement.SelectNodes("setting"))
                {
                    var name = setting.GetAttribute("name");
                    var valueElement = setting["value"];
                    if (string.IsNullOrEmpty(name) || (valueElement == null)) continue;
                    result[name] = new StoredValue(valueElement);
                }
            }
            catch (Exception ex)
            {
                Trace.TraceError($"Unable to read settings from {path}: {ex}");
            }
            return result;
        }

        private static XmlDocument LoadOrCreateDocument(string path)
        {
            var doc = new XmlDocument();
            if (File.Exists(path))
            {
                try
                {
                    doc.Load(path);
                    return doc;
                }
                catch (Exception ex)
                {
                    Trace.TraceError($"Settings file {path} is corrupt and will be recreated: {ex}");
                    doc = new XmlDocument();
                }
            }
            doc.AppendChild(doc.CreateXmlDeclaration("1.0", "utf-8", null));
            doc.AppendChild(doc.CreateElement("configuration"));
            return doc;
        }

        private static XmlElement GetGroupElement(XmlDocument doc, string group, bool create)
        {
            var root = doc.DocumentElement;
            if (root == null)
            {
                if (!create) return null;
                root = (XmlElement)doc.AppendChild(doc.CreateElement("configuration"));
            }
            var userSettings = root["userSettings"];
            if (userSettings == null)
            {
                if (!create) return null;
                userSettings = (XmlElement)root.AppendChild(doc.CreateElement("userSettings"));
            }
            var groupElement = userSettings[group];
            if ((groupElement == null) && create)
            {
                groupElement = (XmlElement)userSettings.AppendChild(doc.CreateElement(group));
            }
            return groupElement;
        }

        private static void SetSetting(XmlDocument doc, XmlElement groupElement, SettingsPropertyValue value)
        {
            var name = value.Name;
            var setting = groupElement.SelectNodes("setting").Cast<XmlElement>().FirstOrDefault(e => e.GetAttribute("name") == name);
            if (setting == null)
            {
                setting = (XmlElement)groupElement.AppendChild(doc.CreateElement("setting"));
            }
            var serializeAs = value.Property.SerializeAs;
            setting.RemoveAll();
            setting.SetAttribute("name", name);
            setting.SetAttribute("serializeAs", serializeAs.ToString());

            var valueElement = (XmlElement)setting.AppendChild(doc.CreateElement("value"));
            switch (value.SerializedValue)
            {
                case null:
                    break;
                case string str when serializeAs == SettingsSerializeAs.Xml:
                    var xml = new XmlDocument();
                    xml.LoadXml(str);
                    valueElement.AppendChild(doc.ImportNode(xml.DocumentElement, true));
                    break;
                case var other:
                    valueElement.InnerText = other.ToString();
                    break;
            }
        }

        private static void SaveDocument(XmlDocument doc, string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var temp = path + ".tmp";
            var xmlSettings = new XmlWriterSettings { Indent = true, IndentChars = "    " };
            using (var writer = XmlWriter.Create(temp, xmlSettings))
            {
                doc.Save(writer);
            }
            File.Move(temp, path, true);
        }



        private readonly struct StoredValue(XmlElement valueElement)
        {
            private readonly string text = valueElement.InnerText;
            private readonly string xml = valueElement.FirstChild is XmlElement child ? child.OuterXml : null;

            public object ToSerializedValue(SettingsSerializeAs serializeAs)
            {
                return serializeAs switch
                {
                    SettingsSerializeAs.Xml => xml ?? text,
                    _ => text,
                };
            }
        }

        /// <summary>
        /// Serialises settings file access between CodeWalker processes.
        /// </summary>
        private readonly struct SettingsLock : IDisposable
        {
            private readonly Mutex mutex;
            private readonly bool owned;

            public SettingsLock()
            {
                mutex = new Mutex(false, MutexName);
                try
                {
                    owned = mutex.WaitOne(TimeSpan.FromSeconds(5));
                }
                catch (AbandonedMutexException)
                {
                    owned = true;
                }
            }

            public void Dispose()
            {
                if (owned) mutex.ReleaseMutex();
                mutex.Dispose();
            }
        }
    }
}
