using System;
using System.Collections.Generic;
using System.Text;
using SDL3;

namespace bario.Render {
	public interface IRenderCommand {
		public void Submit(RenderDevice device, RenderPass pass);
	}

	public readonly struct DrawTextureCommand : IRenderCommand {
		readonly Texture texture;
		readonly Vec2 position;
		readonly Vec2 size;
		readonly Vec2? texPos;
		readonly Vec2? texSize;

		public DrawTextureCommand(Texture texture, Vec2 position, Vec2 size, Vec2? texPos = null, Vec2? texSize = null) {
			this.texture = texture;
			this.position = position;
			this.size = size;
			this.texPos = texPos;
			this.texSize = texSize;
		}

		internal static void DrawTexture(RenderDevice device, RenderPass pass, Texture texture, Vec2 pos, Vec2 size, Vec2? texPos = null, Vec2? texSize = null) {
			Vec2 transformedPos = pass.TransformPosition(pos);
			Vec2 transformedSize = pass.TransformSize(size);
			// If only one of these is defined, ignore
			if (texPos.HasValue && texSize.HasValue) {
				SDL.RenderTexture(
					device.Renderer,
					texture.Handle,
					RenderContext.CreateFRect(texPos.Value.x, texPos.Value.y, texSize.Value.x, texSize.Value.y),
					RenderContext.CreateFRect(transformedPos.x, transformedPos.y, transformedSize.x, transformedSize.y)
				);
			} else {
				SDL.RenderTexture(
					device.Renderer,
					texture.Handle,
					IntPtr.Zero,
					RenderContext.CreateFRect(transformedPos.x, transformedPos.y, transformedSize.x, transformedSize.y)
				);
			}
		}

		public void Submit(RenderDevice device, RenderPass pass) {
			DrawTexture(
				device, pass, texture, position, size, texPos, texSize
			);
		}
	}

	public readonly struct DrawRotatedTextureCommand : IRenderCommand {
		readonly Texture texture;
		readonly Vec2 position;
		readonly Vec2 size;
		readonly Vec2? texPos;
		readonly Vec2? texSize;

		readonly bool flipH;
		readonly bool flipV;
		readonly float angle;
		readonly Vec2? rotCenter;

		public DrawRotatedTextureCommand(
			Texture texture, Vec2 position, Vec2 size,
			float angle = 0f, bool flipH = false, bool flipV = false, Vec2? rotCenter = null,
			Vec2? texPos = null, Vec2? texSize = null
		) {
			this.texture = texture;
			this.position = position;
			this.size = size;
			this.angle = angle;
			this.flipH = flipH;
			this.flipV = flipV;
			this.texPos = texPos;
			this.texSize = texSize;
		}

		public void Submit(RenderDevice device, RenderPass pass) {
			Vec2 transformedPos = pass.TransformPosition(position);
			Vec2 transformedSize = pass.TransformSize(size);
			
			// If this render command could be performed with the basic command
			if (angle == 0f && !flipH && !flipV) {
				DrawTextureCommand.DrawTexture(device, pass, texture, position, size, texPos, texSize);
				return;
			}

			SDL.FlipMode flipMode;

			if (flipH && flipV) {
				flipMode = SDL.FlipMode.HorizontalAndVertical;
			} else if (flipH) {
				flipMode = SDL.FlipMode.Horizontal;
			} else if (flipV) {
				flipMode = SDL.FlipMode.Vertical;
			} else {
				flipMode = SDL.FlipMode.None;
			}

			// Otherwise, we need the extended draw call
			if (texPos.HasValue && texSize.HasValue) {
				if (rotCenter.HasValue) {
					SDL.RenderTextureRotated(
						device.Renderer,
						texture.Handle,
						RenderContext.CreateFRect(texPos.Value.x, texPos.Value.y, texSize.Value.x, texSize.Value.y),
						RenderContext.CreateFRect(transformedPos.x, transformedPos.y, transformedSize.x, transformedSize.y),
						angle,
						RenderContext.CreateFPoint(
							pass.TransformSize(rotCenter.Value).x,
							pass.TransformSize(rotCenter.Value).y
						),
						flipMode
					);
				} else {
					SDL.RenderTextureRotated(
						device.Renderer,
						texture.Handle,
						RenderContext.CreateFRect(texPos.Value.x, texPos.Value.y, texSize.Value.x, texSize.Value.y),
						RenderContext.CreateFRect(transformedPos.x, transformedPos.y, transformedSize.x, transformedSize.y),
						angle,
						IntPtr.Zero,
						flipMode
					);
				}
			} else {
				if (rotCenter.HasValue) {
					SDL.RenderTextureRotated(
						device.Renderer,
						texture.Handle,
						IntPtr.Zero,
						RenderContext.CreateFRect(transformedPos.x, transformedPos.y, transformedSize.x, transformedSize.y),
						angle,
						RenderContext.CreateFPoint(
							pass.TransformSize(rotCenter.Value).x,
							pass.TransformSize(rotCenter.Value).y
						),
						flipMode
					);
				} else {
					SDL.RenderTextureRotated(
						device.Renderer,
						texture.Handle,
						IntPtr.Zero,
						RenderContext.CreateFRect(transformedPos.x, transformedPos.y, transformedSize.x, transformedSize.y),
						angle,
						IntPtr.Zero,
						flipMode
					);
				}
			}
		}
	}

	public readonly struct RectCommand : IRenderCommand {
		readonly Vec2 position;
		readonly Vec2 size;
		readonly SDL.Color color;
		readonly bool filled;

		public RectCommand(Vec2 position, Vec2 size, SDL.Color color, bool filled = true) {
			this.position = position;
			this.size = size;
			this.color = color;
			this.filled = filled;
		}

		public void Submit(RenderDevice device, RenderPass pass) {
			Vec2 transformedPosition = pass.TransformPosition(position);
			Vec2 transformedSize = pass.TransformSize(size);

			SDL.SetRenderDrawColor(device.Renderer, color.R, color.G, color.B, color.A);
			if (filled) {
				SDL.RenderFillRect(
					device.Renderer,
					RenderContext.CreateFRect(
						transformedPosition.x,
						transformedPosition.y,
						transformedSize.x,
						transformedSize.y
					)
				);
			} else {
				SDL.RenderRect(
					device.Renderer,
					RenderContext.CreateFRect(
						transformedPosition.x,
						transformedPosition.y,
						transformedSize.x,
						transformedSize.y
					)
				);
			}
		}
	}

	public readonly struct RenderClippedCommand : IRenderCommand {
		readonly List<IRenderCommand> commands = [];
		readonly int x, y;
		readonly int width, height;

		public RenderClippedCommand(int x, int y, int width, int height) {
			this.x = x;
			this.y = y;
			this.width = width;
			this.height = height;
		}

		public void AddCommand(IRenderCommand command) {
			commands.Add(command);
		}

		public void Submit(RenderDevice device, RenderPass pass) {
			Vec2 physicalClipPos = pass.TransformPosition(new Vec2(x, y));
			Vec2 physicalClipSize = pass.TransformSize(new Vec2(width, height));
			SDL.SetRenderClipRect(device.Renderer, RenderContext.CreateRect((int)physicalClipPos.x, (int)physicalClipPos.y, (int)physicalClipSize.x, (int)physicalClipSize.y));
			foreach (var command in commands) {
				command.Submit(device, pass);
			}
			SDL.SetRenderClipRect(device.Renderer, IntPtr.Zero);
		}
	}

	public readonly struct ClearColorCommand(SDL.Color color) : IRenderCommand {
		readonly SDL.Color color = color;

		public void Submit(RenderDevice device, RenderPass pass) {
			SDL.SetRenderDrawColor(device.Renderer, color.R, color.G, color.B, color.A);
			SDL.RenderClear(device.Renderer);
		}
	}
}
