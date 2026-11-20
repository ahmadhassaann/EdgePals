using System;
using EdgePals.Data;

namespace EdgePals.Core
{
    /// <summary>
    /// Owns the player's persistent progression, stored as a JSON file on disk.
    ///
    /// Progression must never live in PlayerPrefs: PlayerPrefs is easy to lose and
    /// hard to version. Settings are the only exception (see <see cref="ISettingsService"/>).
    /// </summary>
    public interface ISaveService : IGameService
    {
        /// <summary>The loaded profile. Never null after Initialize.</summary>
        SaveData Data { get; }

        /// <summary>True if a save file exists on disk.</summary>
        bool HasSaveFile { get; }

        /// <summary>Absolute path of the save file, useful for debugging on device.</summary>
        string SaveFilePath { get; }

        event Action<SaveData> DataLoaded;
        event Action<SaveData> DataSaved;

        /// <summary>Reads the file from disk, replacing <see cref="Data"/>.</summary>
        void Load();

        /// <summary>Writes <see cref="Data"/> to disk. Returns false if the write failed.</summary>
        bool Save();

        /// <summary>Wipes progression back to a fresh profile and writes it.</summary>
        void ResetProgress();
    }
}
