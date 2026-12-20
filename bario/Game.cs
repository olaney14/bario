using bario.Render;
using SDL3;
using System;
using System.Collections.Generic;
using System.Text;

namespace bario {
	internal class Game {
		public const int FRAME_WIDTH = 320;
		public const int FRAME_HEIGHT = 180;

		public LevelHandle Level { get; private set; }
		public Player Player { get; private set; }
		public Camera Camera { get; private set; } = new Camera(new Vec2(0, 0), new Vec2(FRAME_WIDTH, FRAME_HEIGHT));

		private readonly RenderContext ctx;

		public bool shouldExit = false;

		private IntPtr renderTexture;
		public Editor Editor { get; private set; }

		public Game(RenderContext ctx) {
			this.ctx = ctx;

			Player.RegisterTextures(ctx);
			bario.Level.RegisterLevelTextures(ctx);

			renderTexture = SDL.CreateTexture(
				ctx.Device.Renderer,
				SDL.PixelFormat.RGBA8888,
				SDL.TextureAccess.Target,
				FRAME_WIDTH,
				FRAME_HEIGHT
			);
			SDL.SetTextureScaleMode(renderTexture, SDL.ScaleMode.PixelArt);
			SDL.GetTextureSize(renderTexture, out float w, out float h);

			Level = new LevelHandle(bario.Level.DebugLevel());
			Player = new Player(Level);
			Editor = new Editor(ctx, Level, Player);
		}

		public void Update(double dt, Input input) {
			Player.BeginFixedUpdate();
			Camera.BeginFixedUpdate();
			Player.Update(input);
			Camera.Update(Player, Level, dt);
			Editor.Update(input, Camera);
		}

		public void Render(Input input, float interpolation) {
			//// Render to lower-res texture
			//SDL.SetRenderTarget(ctx.Renderer, renderTexture);

			//SDL.SetRenderDrawColor(ctx.Renderer, 0, 0, 0, 255);
			//SDL.RenderClear(ctx.Renderer);

			//Level.Render(ctx);
			//Player.Render(ctx);

			//editor.Render(input, ctx);

			//// Render scaled texture to window
			//SDL.GetWindowSize(ctx.Window, out int windowWidth, out int windowHeight);

			//int scaleX = windowWidth / FRAME_WIDTH;
			//int scaleY = windowHeight / FRAME_HEIGHT;
			//ctx.SetPixelScale(Math.Max(1, Math.Min(scaleX, scaleY)));

			//int scaledWidth = FRAME_WIDTH * ctx.PixelScale;
			//int scaledHeight = FRAME_HEIGHT * ctx.PixelScale;
			//int offsetX = (windowWidth - scaledWidth) / 2;
			//int offsetY = (windowHeight - scaledHeight) / 2;
			//// Console.WriteLine($"{scaledWidth}, {scaledHeight}, {scaleX}, {scaleY}");

			//SDL.FRect dest = RenderContext.CreateFRect(offsetX, offsetY, scaledWidth, scaledHeight);

			//SDL.SetRenderTarget(ctx.Renderer, IntPtr.Zero);
			//SDL.RenderClear(ctx.Renderer);

			//SDL.SetTextureScaleMode(renderTexture, SDL.ScaleMode.Nearest);
			//SDL.RenderTexture(ctx.Renderer, renderTexture, IntPtr.Zero, dest);

			//SDL.RenderPresent(ctx.Renderer);

			ctx.BeginFrame(RenderContext.CreateColor(0, 0, 0, 255));

			RenderPass world = ctx.BeginWorldPass(Camera, Camera.GetRenderPosition(interpolation));
			Level.Current.Render(world);
			Player.Render(world, interpolation);
			Editor.RenderWorld(input, world);
			ctx.SubmitPass(world);

			RenderPass ui = ctx.BeginUIPass();
			Editor.RenderUI(input, ui);
			ctx.SubmitPass(ui);

			ctx.Present();
		}
	}
}
