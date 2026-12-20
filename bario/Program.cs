using bario.Render;
using SDL3;
using Serilog;

namespace bario {
	internal static class Program {
		public const string APP_NAME = "bario";
		public const string APP_IDENTIFIER = "com.olaney.bario";
		public const string WINDOW_TITLE = "bario";
		public const int DEFAULT_WINDOW_WIDTH = Game.FRAME_WIDTH * 4;
		public const int DEFAULT_WINDOW_HEIGHT = Game.FRAME_HEIGHT * 4;

		private const double PHYSICS_STEP = 1.0 / 60.0;
		private const double MAX_FRAME_TIME = 0.25;

		[STAThread]
		private static int Main(string[] args) {
			Log.Logger = new LoggerConfiguration()
				.MinimumLevel.Debug()
				.WriteTo.Console()
				.CreateLogger();

			RenderContext? ctx = null;
			Input input = new();
			
			try {
				ctx = RenderContext.Create(
					APP_NAME, 
					APP_IDENTIFIER, 
					WINDOW_TITLE,
					DEFAULT_WINDOW_WIDTH, 
					DEFAULT_WINDOW_HEIGHT
				);

				Game game = new(ctx);

				double previousTime = Common.GetTime();
				double accumulator = 0.0;

				while (!game.shouldExit) {
					while (SDL.PollEvent(out var sdlEvent)) {
						if (sdlEvent.Type == (uint)SDL.EventType.Quit) {
							return 0;
						}

						if (sdlEvent.Type == (uint)SDL.EventType.KeyDown && !sdlEvent.Key.Repeat) {
							input.KeyPressed(sdlEvent.Key.Key);
						} else if (sdlEvent.Type == (uint)SDL.EventType.KeyUp) {
							input.KeyReleased(sdlEvent.Key.Key);
						} else if (sdlEvent.Type == (uint)SDL.EventType.MouseButtonDown) {
							if (Input.FromSDLButtonIndex(sdlEvent.Button.Button) is MouseButton button) {
								input.MouseButtonPressed(button);
							}
						} else if (sdlEvent.Type == (uint)SDL.EventType.MouseButtonUp) {
							if (Input.FromSDLButtonIndex(sdlEvent.Button.Button) is MouseButton button) {
								input.MouseButtonReleased(button);
							}
						} else if (sdlEvent.Type == (uint)SDL.EventType.MouseMotion) {
							input.MouseMoved(new(sdlEvent.Motion.X, sdlEvent.Motion.Y), new(sdlEvent.Motion.XRel, sdlEvent.Motion.YRel));
						} else if (sdlEvent.Type == (uint)SDL.EventType.MouseWheel) {
							input.Scrolled(new (sdlEvent.Wheel.X, sdlEvent.Wheel.Y));
						} else if (sdlEvent.Type == (uint)SDL.EventType.WindowResized) {
							ctx.OnResize(sdlEvent.Window.Data1, sdlEvent.Window.Data2);
						}
					}

					FileDialogs.Pump();

					// Separate update and render step
					double currentTime = Common.GetTime();
					double frameTime = Math.Min(currentTime - previousTime, MAX_FRAME_TIME);

					previousTime = currentTime;
					accumulator += frameTime;

					// Events
					while (accumulator >= PHYSICS_STEP) {
						game.Update(PHYSICS_STEP, input);
						accumulator -= PHYSICS_STEP;

						// on 144hz, render is called more often than update so "just-presses" are ignored sometimes
						// on < 60hz, the same problem exists if render acesses update so be careful
						input.Update();
					}

					float interpolation = (float)(accumulator / PHYSICS_STEP);
					game.Render(input, interpolation);
				}
			
				return 0;
			} catch (Exception ex) {
				SDL.LogError(SDL.LogCategory.Application, ex.Message);
				return 1;
			} finally {
				ctx?.Dispose();
				Log.CloseAndFlush();
			}
		}
	}
}
