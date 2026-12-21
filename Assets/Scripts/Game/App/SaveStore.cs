using System;
using System.IO;
using Offgrid.Core;
using UnityEngine;

namespace Offgrid.Game
{
    /// <summary>
    /// Versioned local save storage. Writes are atomic (temp file then move) and the previous good save
    /// is kept as a rolling backup. Recovery rules live in Offgrid.Core.SaveCodec.
    /// </summary>
    public sealed class SaveStore
    {
        public readonly string Folder;
        public string SavePath { get { return Path.Combine(Folder, "offgrid_save.json"); } }
        public string BackupPath { get { return Path.Combine(Folder, "offgrid_save.backup.json"); } }
        public string TempPath { get { return Path.Combine(Folder, "offgrid_save.tmp"); } }
        public string CorruptCopyPath { get { return Path.Combine(Folder, "offgrid_save.corrupt.json"); } }

        public SaveStore(string folder)
        {
            Folder = string.IsNullOrEmpty(folder) ? Application.persistentDataPath : folder;
            try { Directory.CreateDirectory(Folder); } catch (Exception) { }
        }

        public SaveLoadResult Load(GameCatalog catalog, long nowUnix)
        {
            string primary = ReadIfExists(SavePath);
            string backup = ReadIfExists(BackupPath);
            var result = SaveCodec.Recover(primary, backup, catalog, nowUnix);
            if (result.LoadedFromBackup)
            {
                // Keep the corrupt primary for diagnostics instead of losing it.
                try { if (primary != null) File.WriteAllText(CorruptCopyPath, primary); } catch (Exception) { }
            }
            return result;
        }

        public bool Save(SaveData data)
        {
            if (data == null) return false;
            try
            {
                Directory.CreateDirectory(Folder);
                data.LastSavedAtUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                string json = SaveCodec.Serialize(data);

                // Rotate the previous save into the backup slot, but only when it looks like a complete document.
                if (File.Exists(SavePath))
                {
                    string current = File.ReadAllText(SavePath);
                    string trimmed = current.Trim();
                    if (trimmed.Length > 2 && trimmed[0] == '{' && trimmed[trimmed.Length - 1] == '}')
                    {
                        File.WriteAllText(BackupPath, current);
                    }
                }

                File.WriteAllText(TempPath, json);
                if (File.Exists(SavePath)) File.Delete(SavePath);
                File.Move(TempPath, SavePath);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError("OFFGRID AR: save failed: " + ex.Message);
                return false;
            }
        }

        public void DeleteAll()
        {
            try
            {
                if (File.Exists(SavePath)) File.Delete(SavePath);
                if (File.Exists(BackupPath)) File.Delete(BackupPath);
                if (File.Exists(TempPath)) File.Delete(TempPath);
                if (File.Exists(CorruptCopyPath)) File.Delete(CorruptCopyPath);
            }
            catch (Exception ex)
            {
                Debug.LogError("OFFGRID AR: could not delete save: " + ex.Message);
            }
        }

        private static string ReadIfExists(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                return File.ReadAllText(path);
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
