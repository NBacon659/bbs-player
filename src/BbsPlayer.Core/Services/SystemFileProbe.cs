using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BbsPlayer.Core.Common;

namespace BbsPlayer.Core.Services
{
    /// <summary>The real file system.</summary>
    public sealed class SystemFileProbe : IFileProbe
    {
        public bool FileExists(string path) => File.Exists(path);

        public bool DirectoryExists(string path) => Directory.Exists(path);

        public string? GetVolumeLabel(string driveRoot)
        {
            try
            {
                var drive = new DriveInfo(driveRoot);
                return drive.IsReady ? drive.VolumeLabel : null;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                return null; // Drive went away, or the root is not a drive.
            }
        }
    }

    /// <summary>The optical drives on this machine.</summary>
    public sealed class SystemDiscDrives : IDiscDrives
    {
        private readonly IFileProbe _probe;

        public SystemDiscDrives(IFileProbe probe)
        {
            _probe = probe;
        }

        public IReadOnlyList<DiscDrive> GetDrives()
        {
            var drives = new List<DiscDrive>();

            foreach (var drive in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.CDRom))
            {
                var letter = PathText.TrimTrailingSeparators(drive.Name);
                var ready = drive.IsReady;
                var label = ready ? _probe.GetVolumeLabel(drive.Name) : null;

                var name = !ready ? $"{letter} (no disc)"
                    : string.IsNullOrWhiteSpace(label) ? letter
                    : $"{label} ({letter})";

                drives.Add(new DiscDrive(drive.Name, name, ready));
            }

            return drives;
        }
    }
}
