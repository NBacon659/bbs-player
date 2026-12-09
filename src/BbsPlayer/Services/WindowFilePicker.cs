using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BbsPlayer.Core.Services;
using Windows.Storage.Pickers;

namespace BbsPlayer.Services
{
    /// <summary>The Windows file-open dialog, owned by the app window.</summary>
    public sealed class WindowFilePicker : IFilePicker
    {
        private readonly Func<IntPtr> _getWindowHandle;

        public WindowFilePicker(Func<IntPtr> getWindowHandle)
        {
            _getWindowHandle = getWindowHandle;
        }

        public async Task<string?> PickFileAsync(IReadOnlyList<string> extensions)
        {
            var picker = new FileOpenPicker { SuggestedStartLocation = PickerLocationId.VideosLibrary };
            foreach (var extension in extensions) picker.FileTypeFilter.Add(extension);

            // Unpackaged WinUI 3 apps must tell the picker which window owns it.
            WinRT.Interop.InitializeWithWindow.Initialize(picker, _getWindowHandle());

            var file = await picker.PickSingleFileAsync();
            return file?.Path;
        }
    }
}
