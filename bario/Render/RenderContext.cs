using SDL3;
using Serilog;
using System;
using System.Collections.Generic;
using System.Text;

namespace bario.Render {
	public class RenderContext {
		private bool _disposed;

		public RenderDevice Device { get; }
		public RenderViewport Viewport { get; private set; }
		public int LogicalWidth { get; } = 320;
		public int LogicalHeight { get; } = 180;

		private RenderContext(IntPtr window, IntPtr renderer, int physicalWidth, int physicalHeight) {
			Device = new RenderDevice(window, renderer);
			Viewport = new RenderViewport(
				0,
				0,
				1,
				physicalWidth,
				physicalHeight,
				LogicalWidth,
				LogicalHeight
			);
		}

		public static RenderContext Create(
			string appName,
			string appIdentifier,
			string windowTitle,
			int width,
			int height,
			SDL.InitFlags initFlags = SDL.InitFlags.Video,
			SDL.RendererLogicalPresentation presentation = SDL.RendererLogicalPresentation.Letterbox
		) {
			SDL.SetAppMetadata(appName, "1.0", appIdentifier);

			if (!SDL.Init(initFlags)) {
				throw new InvalidOperationException($"Couldn't initialize SDL: {SDL.GetError()}");
			}

			if (!SDL.CreateWindowAndRenderer(
				windowTitle,
				width,
				height,
				SDL.WindowFlags.Resizable,
				out var window,
				out var renderer
			)) {
				SDL.Quit();
				throw new InvalidOperationException($"Couldn't create window / renderer: {SDL.GetError()}");
			}

			// SDL.SetRenderLogicalPresentation(renderer, width, height, presentation);
			SDL.SetRenderVSync(renderer, 1); // normal vsync

			TextureRegistry.Init(renderer);

			RenderContext ctx = new(window, renderer, width, height);
			ctx.OnResize(width, height);
			return ctx;
		}

		public void OnResize(int newWidth, int newHeight) {
			int scaleX = newWidth / LogicalWidth;
			int scaleY = newHeight / LogicalHeight;
			int scale = Math.Max(1, Math.Min(scaleX, scaleY));

			int viewportWidth = LogicalWidth * scale;
			int viewportHeight = LogicalHeight * scale;

			Console.WriteLine($"Window resized to {newWidth}x{newHeight}, scale={scale}, viewport={viewportWidth}x{viewportHeight}");

			Viewport = new RenderViewport(
				(newWidth - viewportWidth) / 2,
				(newHeight - viewportHeight) / 2,
				scale,
				viewportWidth,
				viewportHeight,
				LogicalWidth,
				LogicalHeight
			);
		}

		public void Dispose() {
			if (_disposed) {
				return;
			}

			Device.Dispose();

			SDL.Quit();
			_disposed = true;
		}

		private bool CheckStateValid() {
			if (_disposed) {
				Log.Error("Attempted to render after render context was disposed");
				return false;
			}

			return true;
		}

		public RenderPass BeginWorldPass(Camera camera, Vec2? cameraPosition = null) {
			return new RenderPass(
				RenderSpace.World,
				Viewport,
				camera,
				cameraPosition
			);
		}

		public RenderPass BeginUIPass() {
			return new RenderPass(
				RenderSpace.Screen,
				Viewport,
				null
			);
		}

		public void SubmitPass(RenderPass pass) {
			foreach (var command in pass.GetCommandBuffer()) {
				command.Submit(Device, pass);
			}
		}

		public void BeginFrame(SDL.Color clearColor) {
			Device.BeginFrame(clearColor);
		}

		public void Present() {
			Device.EndFrame();
		}

		//public Vec2 ScreenToWorld(Vec2 screen) {
		//	return screen + Camera.origin;
		//}

		//public Vec2 WorldToScreen(Vec2 world) {
		//	return world - Camera.origin;
		//}

		//// Draw a texture in world coordinates
		//public void DrawTexture(Texture texture, Vec2 pos) {
		//	if (!CheckStateValid()) { return; }

		//	Vec2 screen = WorldToScreen(pos);
		//	SDL.FRect dest = CreateFRect(screen.x, screen.y, texture.Width, texture.Height);

		//	SDL.RenderTexture(Renderer, texture.Handle, IntPtr.Zero, dest);
		//}

		//public void DrawTexture(Texture texture, Vec2 texPos, Vec2 texSize, Vec2 pos) {
		//	if (!CheckStateValid()) { return; }

		//	SDL.FRect src = CreateFRect(texPos.x, texPos.y, texSize.x, texSize.y);
		//	Vec2 screen = WorldToScreen(pos);
		//	SDL.FRect dest = CreateFRect(screen.x, screen.y, texSize.x, texSize.y);

		//	SDL.RenderTexture(Renderer, texture.Handle, src, dest);
		//}

		//public void DrawTextureScreenSpace(Texture texture, Vec2 pos, Vec2 size) {
		//	SDL.FRect dest = CreateFRect(pos.x, pos.y, size.x, size.y);
		//	SDL.RenderTexture(Renderer, texture.Handle, IntPtr.Zero, dest);
		//}

		//public void DrawTextureFlipped(Texture texture, Vec2 texPos, Vec2 texSize, Vec2 pos, bool flipH, bool flipV) {
		//	if (!CheckStateValid()) { return; }

		//	SDL.FRect src = CreateFRect(texPos.x, texPos.y, texSize.x, texSize.y);
		//	Vec2 screen = WorldToScreen(pos);
		//	SDL.FRect dest = CreateFRect(screen.x, screen.y, texSize.x, texSize.y);

		//	SDL.FlipMode flipMode = SDL.FlipMode.None;

		//	if (flipH && flipV) {
		//		flipMode = SDL.FlipMode.HorizontalAndVertical;
		//	} else if (flipH) {
		//		flipMode = SDL.FlipMode.Horizontal;
		//	} else if (flipV) {
		//		flipMode = SDL.FlipMode.Vertical;
		//	}

		//	SDL.RenderTextureRotated(
		//		Renderer,
		//		texture.Handle,
		//		src,
		//		dest,
		//		0.0,
		//		IntPtr.Zero,
		//		flipMode
		//	);
		//}

		//public void ClearColor(SDL.Color color) {
		//	SDL.SetRenderDrawColor(Renderer, color.R, color.G, color.B, color.A);
		//	SDL.RenderClear(Renderer);
		//}

		//public void ClearColor(byte r, byte g, byte b) {
		//	SDL.SetRenderDrawColor(Renderer, r, g, b, 255);
		//	SDL.RenderClear(Renderer);
		//}

		public static SDL.Rect CreateRect(int x, int y, int w, int h) {
			return new SDL.Rect {
				X = x,
				Y = y,
				W = w,
				H = h
			};
		}

		public static SDL.FRect CreateFRect(float x, float y, float w, float h) {
			return new SDL.FRect {
				X = x,
				Y = y,
				W = w,
				H = h
			};
		}

		public static SDL.Point CreatePoint(int x, int y) {
			return new SDL.Point {
				X = x,
				Y = y
			};
		}

		public static SDL.FPoint CreateFPoint(float x, float y) {
			return new SDL.FPoint {
				X = x,
				Y = y
			};
		}

		public static SDL.Color CreateColor(byte r, byte g, byte b, byte a) {
			return new SDL.Color {
				R = r,
				G = g,
				B = b,
				A = a
			};
		}

		//public void FillRect(float x, float y, float width, float height, byte r, byte g, byte b, byte a) {
		//	SDL.SetRenderDrawColor(Renderer, r, g, b, 255);

		//	SDL.FRect rect = CreateFRect(x, y, width, height);

		//	SDL.RenderFillRect(Renderer, rect);
		//}

		//public void StrokeRect(float x, float y, float width, float height, byte r, byte g, byte b, byte a) {
		//	SDL.SetRenderDrawColor(Renderer, r, g, b, 255);

		//	SDL.FRect rect = CreateFRect(x, y, width, height);

		//	SDL.RenderRect(Renderer, rect);
		//}

		//public void SetPixelScale(int newScale) {
		//	PixelScale = newScale;
		//}

		//public Vec2 WindowToGame(Vec2 windowPos) {
		//	SDL.GetWindowSize(Window, out int windowW, out int windowH);

		//	int offsetX = (windowW - Game.FRAME_WIDTH * PixelScale) / 2;
		//	int offsetY = (windowH - Game.FRAME_HEIGHT * PixelScale) / 2;

		//	return new Vec2(
		//		(windowPos.x - offsetX) / PixelScale + Camera.Left,
		//		(windowPos.y - offsetY) / PixelScale + Camera.Top
		//	);
		//}

		//public Vec2 MouseWorld(Input input) {
		//	return WindowToGame(input.GetMousePosition());
		//}
	}
}
