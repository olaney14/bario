using bario.Audio;
using bario.Render;
using SDL3;
using System;
using System.Collections.Generic;
using System.Text;

namespace bario {
	public sealed class Game {
		public const int FRAME_WIDTH = 320;
		public const int FRAME_HEIGHT = 180;

		public AudioSystem Audio { get; private set; }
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

			Audio = new AudioSystem();
			Level = new LevelHandle(bario.Level.DebugLevel(this));
			Player = new Player(this);
			Editor = new Editor(ctx, this);

			Level.Current.OnLoad();
		}

		public void Update(double dt, Input input) {
			Player.BeginFixedUpdate();
			Camera.BeginFixedUpdate();
			Player.Update(input);
			Camera.Update(Player, Level, dt);
			Editor.Update(input, Camera);
		}

		public void Render(Input input, float interpolation) {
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
