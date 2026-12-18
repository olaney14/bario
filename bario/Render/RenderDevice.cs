using System;
using System.Collections.Generic;
using System.Text;
using SDL3;

namespace bario.Render {
	public sealed class RenderDevice {
		public IntPtr Window { get; }
		public IntPtr Renderer { get; }

		public RenderDevice(IntPtr window, IntPtr renderer) {
			Window = window;
			Renderer = renderer;
		}

		public void BeginFrame(SDL.Color clearColor) {
			SDL.SetRenderDrawColor(Renderer, clearColor.R, clearColor.G, clearColor.B, clearColor.A);
			SDL.RenderClear(Renderer);
		}

		public void EndFrame() {
			SDL.RenderPresent(Renderer);
		}

		public void SetRenderTarget(IntPtr texture) {
		
		}

		public void Dispose() {
			if (Renderer != IntPtr.Zero) {
				SDL.DestroyRenderer(Renderer);
			}

			if (Window != IntPtr.Zero) {
				SDL.DestroyWindow(Window);
			}
		}
	}
}
