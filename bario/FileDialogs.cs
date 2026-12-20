using SDL3;
using System;
using System.Collections.Concurrent;
using System.IO;
using System.Runtime.InteropServices;
using static SDL3.SDL;

namespace bario {
	/// <summary>
	/// Thin wrapper over SDL3's native open/save dialogs.
	/// Dialogs are asynchronous: the callback may fire on another thread, so results
	/// are queued and delivered when you call Pump() from your main loop.
	/// </summary>
	public static class FileDialogs {
		private static readonly ConcurrentQueue<Action> pending = new();

		private sealed class DialogRequest(Action<string?> onPicked, SDL.DialogFileFilter[] filters) : IDisposable {
			public Action<string?> OnPicked { get; } = onPicked;
			public SDL.DialogFileFilter[] Filters { get; } = filters;

			public void Dispose() {
				foreach (SDL.DialogFileFilter filter in Filters) filter.Dispose();
			}
		}

		// Held in a static field so the GC can't collect the delegate while SDL still holds it.
		private static readonly SDL.DialogFileCallback callback = OnDialogResult;

		/// <summary>Call once per frame on the main thread.</summary>
		public static void Pump() {
			while (pending.TryDequeue(out Action? action)) action();
		}

		/// <param name="onPicked">Receives the chosen path, or null if cancelled or failed.</param>
		/// <param name="pattern">Semicolon-separated extensions without dots, e.g. "bario;json".</param>
		public static void ShowOpen(IntPtr window, Action<string?> onPicked,
				string filterName = "Level files", string pattern = "json", string? startPath = null) {
			SDL.DialogFileFilter[] filters = [new DialogFileFilter(filterName, pattern)];
			StartDialog(onPicked, filters, (userdata, dialogFilters) =>
				SDL.ShowOpenFileDialog(callback, userdata, window,
					dialogFilters, dialogFilters.Length, startPath, false));
		}

		public static void ShowSave(IntPtr window, Action<string?> onPicked,
				string filterName = "Level files", string pattern = "json", string? startPath = null) {
			SDL.DialogFileFilter[] filters = [new DialogFileFilter(filterName, pattern)];
			StartDialog(path => onPicked(path is null ? null : Path.ChangeExtension(path, ".json")),
				filters, (userdata, dialogFilters) =>
					SDL.ShowSaveFileDialog(callback, userdata, window,
						dialogFilters, dialogFilters.Length, startPath));
		}

		private static void StartDialog(Action<string?> onPicked, SDL.DialogFileFilter[] filters,
				Action<IntPtr, SDL.DialogFileFilter[]> showDialog) {
			var request = new DialogRequest(onPicked, filters);
			GCHandle handle = GCHandle.Alloc(request);
			try {
				showDialog(GCHandle.ToIntPtr(handle), filters);
			} catch {
				request.Dispose();
				handle.Free();
				throw;
			}
		}

		private static void OnDialogResult(IntPtr userdata, IntPtr fileList, int filter) {
			GCHandle handle = GCHandle.FromIntPtr(userdata);
			var request = (DialogRequest)handle.Target!;

			// fileList is a null-terminated array of UTF-8 strings.
			//   NULL pointer      -> error
			//   first entry NULL  -> user cancelled
			string? path = null;
			if (fileList != IntPtr.Zero) {
				IntPtr first = Marshal.ReadIntPtr(fileList);
				if (first != IntPtr.Zero) path = Marshal.PtrToStringUTF8(first);
			}

			handle.Free();
			request.Dispose();
			pending.Enqueue(() => request.OnPicked(path));
		}
	}
}

// ---------------------------------------------------------------------------
// Usage (e.g. in Editor.Update or your main loop):
//
//   if (ctrl && input.GetKeyJustPressed(SDL3.SDL.Keycode.S)) {
//       FileDialogs.ShowSave(windowHandle, path => {
//           if (path == null) return;                    // cancelled
//           var file = TileMapConverter.ToFile(level.TileMap, names, "My Level");
//           LevelSerializer.Save(path, file);
//       });
//   }
//
//   // once per frame, on the main thread:
//   FileDialogs.Pump();
// ---------------------------------------------------------------------------