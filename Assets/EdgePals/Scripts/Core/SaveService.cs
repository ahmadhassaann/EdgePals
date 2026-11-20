using System;
using System.IO;
using EdgePals.Data;
using EdgePals.Utilities;
using UnityEngine;

namespace EdgePals.Core
{
    /// <summary>
    /// JSON file implementation of <see cref="ISaveService"/>.
    ///
    /// Writes go to a temporary file first and only then replace the real save, so a
    /// crash or a phone shutdown mid-write cannot leave the player with a truncated
    /// profile. A corrupt file is moved aside rather than deleted, so it can be
    /// inspected instead of silently throwing the player's progress away.
    /// </summary>
    public sealed class SaveService : ISaveService
    {
        private const string TempExtension = ".tmp";
        private const string BackupExtension = ".bak";
        private const string CorruptExtension = ".corrupt";

        private readonly string _fileName;

        public SaveData Data { get; private set; } = new SaveData();

        public string SaveFilePath { get; private set; } = string.Empty;

        public bool HasSaveFile => !string.IsNullOrEmpty(SaveFilePath) && File.Exists(SaveFilePath);

        public event Action<SaveData> DataLoaded;
        public event Action<SaveData> DataSaved;

        /// <param name="fileName">File name only, resolved against Application.persistentDataPath.</param>
        public SaveService(string fileName)
        {
            _fileName = string.IsNullOrWhiteSpace(fileName) ? "edgepals_save.json" : fileName.Trim();
        }

        public void Initialize()
        {
            // persistentDataPath is only valid at runtime, so the path is resolved here
            // rather than in the constructor.
            SaveFilePath = Path.Combine(Application.persistentDataPath, _fileName);
            Load();
        }

        public void Shutdown()
        {
            Save();
            DataLoaded = null;
            DataSaved = null;
        }

        public void Load()
        {
            if (!HasSaveFile)
            {
                GameLog.Info($"No save file at '{SaveFilePath}'. Starting a new profile.");
                Data = new SaveData();
                DataLoaded?.Invoke(Data);
                return;
            }

            try
            {
                string json = File.ReadAllText(SaveFilePath);
                SaveData loaded = JsonUtility.FromJson<SaveData>(json);

                if (loaded == null)
                {
                    throw new InvalidDataException("JsonUtility returned null.");
                }

                loaded.SanitiseAfterLoad();
                Migrate(loaded);
                Data = loaded;

                GameLog.Info($"Save loaded from '{SaveFilePath}' (version {Data.saveVersion}).");
            }
            catch (Exception exception)
            {
                GameLog.Error($"Save file is unreadable and was set aside: {exception.Message}");
                QuarantineCorruptFile();
                Data = new SaveData();
            }

            DataLoaded?.Invoke(Data);
        }

        public bool Save()
        {
            if (string.IsNullOrEmpty(SaveFilePath))
            {
                GameLog.Error("Save requested before SaveService.Initialize. Nothing was written.");
                return false;
            }

            try
            {
                Data.saveVersion = SaveData.CurrentSaveVersion;
                Data.lastSavedUnixTime = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

                string json = JsonUtility.ToJson(Data, Application.isEditor);
                string tempPath = SaveFilePath + TempExtension;

                File.WriteAllText(tempPath, json);
                CommitTempFile(tempPath);

                DataSaved?.Invoke(Data);
                return true;
            }
            catch (Exception exception)
            {
                GameLog.Error($"Failed to write save file: {exception.Message}");
                return false;
            }
        }

        public void ResetProgress()
        {
            GameLog.Info("Resetting player progression.");
            Data = new SaveData();
            Save();
            DataLoaded?.Invoke(Data);
        }

        /// <summary>
        /// Moves the freshly written temp file over the real save.
        /// File.Replace is atomic where supported; some Android storage drivers reject it,
        /// so a delete-then-move fallback keeps saving working on those devices.
        /// </summary>
        private void CommitTempFile(string tempPath)
        {
            if (!File.Exists(SaveFilePath))
            {
                File.Move(tempPath, SaveFilePath);
                return;
            }

            try
            {
                File.Replace(tempPath, SaveFilePath, SaveFilePath + BackupExtension);
            }
            catch (Exception exception)
            {
                GameLog.Warning($"Atomic replace unavailable ({exception.Message}). Using fallback write.");
                File.Delete(SaveFilePath);
                File.Move(tempPath, SaveFilePath);
            }
        }

        /// <summary>Renames an unreadable save so it is not overwritten and can be inspected later.</summary>
        private void QuarantineCorruptFile()
        {
            try
            {
                string corruptPath = SaveFilePath + CorruptExtension;
                if (File.Exists(corruptPath))
                {
                    File.Delete(corruptPath);
                }

                File.Move(SaveFilePath, corruptPath);
            }
            catch (Exception exception)
            {
                GameLog.Error($"Could not quarantine the corrupt save file: {exception.Message}");
            }
        }

        /// <summary>Upgrades older files to the current layout (the steps live in <see cref="SaveData.MigrateToCurrent"/>).</summary>
        private static void Migrate(SaveData data)
        {
            if (data.saveVersion > SaveData.CurrentSaveVersion)
            {
                GameLog.Warning(
                    $"Save file version {data.saveVersion} is newer than this build " +
                    $"({SaveData.CurrentSaveVersion}). Loading it as-is.");
                return;
            }

            int from = data.saveVersion;
            if (data.MigrateToCurrent())
            {
                GameLog.Info($"Migrated save from version {from} to {SaveData.CurrentSaveVersion}.");
            }
        }
    }
}
