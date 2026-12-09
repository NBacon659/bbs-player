using System.Collections.Generic;
using System.Threading.Tasks;

namespace BbsPlayer.Core.Services
{
    /// <summary>Questions about the file system, behind an interface so logic can be tested without one.</summary>
    public interface IFileProbe
    {
        bool FileExists(string path);

        bool DirectoryExists(string path);

        /// <summary>The volume label of a drive root such as "E:\", or null when unknown.</summary>
        string? GetVolumeLabel(string driveRoot);
    }

    public sealed record DiscDrive(string Root, string DisplayName, bool IsReady);

    public interface IDiscDrives
    {
        IReadOnlyList<DiscDrive> GetDrives();
    }

    /// <summary>Asks the user to choose a file. Implemented by the app shell.</summary>
    public interface IFilePicker
    {
        /// <param name="extensions">Extensions with the dot, or "*" for any file.</param>
        /// <returns>The chosen path, or null if the user cancelled.</returns>
        Task<string?> PickFileAsync(IReadOnlyList<string> extensions);
    }

    public interface ISettingsStore
    {
        AppSettings Settings { get; }

        void Save();
    }
}
