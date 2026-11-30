using DigitalRiseModel;
using DigitalRiseModel.Gltf;
using Microsoft.Xna.Framework.Graphics;

namespace DigitalRiseModel.Tests;

public sealed class ModelLoadFlagsTests
{
	[Fact]
	public void Values_AreStable()
	{
		Assert.Equal(0, (int)ModelLoadFlags.None);
		Assert.Equal(1, (int)ModelLoadFlags.ReadableBuffers);
		Assert.Equal(2, (int)ModelLoadFlags.KeepSourceGeometry);
		Assert.Equal(4, (int)ModelLoadFlags.EnsureUVs);
		Assert.Equal(8, (int)ModelLoadFlags.EnsureUV1);
		Assert.Equal(16, (int)ModelLoadFlags.IgnoreExternalTextures);
		Assert.Equal(32, (int)ModelLoadFlags.IgnoreEmbeddedTextures);
		Assert.Equal(48, (int)ModelLoadFlags.IgnoreTextures);
	}

	[Fact]
	public void IgnoreTextures_CombinesBothTextureFlags()
	{
		Assert.Equal(
			ModelLoadFlags.IgnoreExternalTextures | ModelLoadFlags.IgnoreEmbeddedTextures,
			ModelLoadFlags.IgnoreTextures);
		Assert.True(ModelLoadFlags.IgnoreTextures.HasFlag(ModelLoadFlags.IgnoreExternalTextures));
		Assert.True(ModelLoadFlags.IgnoreTextures.HasFlag(ModelLoadFlags.IgnoreEmbeddedTextures));
	}

	[Fact]
	public void IgnoreExternalTextures_DoesNotAffectEmbeddedTextures()
	{
		Assert.True(ModelLoadFlags.IgnoreExternalTextures.HasFlag(ModelLoadFlags.IgnoreExternalTextures));
		Assert.False(ModelLoadFlags.IgnoreExternalTextures.HasFlag(ModelLoadFlags.IgnoreEmbeddedTextures));
	}

	[Fact]
	public void IgnoreEmbeddedTextures_DoesNotAffectExternalTextures()
	{
		Assert.True(ModelLoadFlags.IgnoreEmbeddedTextures.HasFlag(ModelLoadFlags.IgnoreEmbeddedTextures));
		Assert.False(ModelLoadFlags.IgnoreEmbeddedTextures.HasFlag(ModelLoadFlags.IgnoreExternalTextures));
	}

	[Fact]
	public void TextureFlags_DoNotChangeBufferUsage()
	{
		Assert.Equal(
			BufferUsage.WriteOnly,
			GltfLoader.GetBufferUsage(ModelLoadFlags.IgnoreTextures));
	}

	[Theory]
	[InlineData("textures/base.png", true)]
	[InlineData("base.png", true)]
	[InlineData("DATA:image/png;base64,AAAA", false)]
	[InlineData("data:image/png;base64,AAAA", false)]
	[InlineData("", false)]
	[InlineData(null, false)]
	public void IsExternalImage_ClassifiesUri(string? uri, bool expected)
	{
		Assert.Equal(expected, GltfLoader.IsExternalImage(uri));
	}

	[Theory]
	[InlineData(true, ModelLoadFlags.None, false)]
	[InlineData(true, ModelLoadFlags.IgnoreExternalTextures, true)]
	[InlineData(true, ModelLoadFlags.IgnoreEmbeddedTextures, false)]
	[InlineData(true, ModelLoadFlags.IgnoreTextures, true)]
	[InlineData(false, ModelLoadFlags.None, false)]
	[InlineData(false, ModelLoadFlags.IgnoreExternalTextures, false)]
	[InlineData(false, ModelLoadFlags.IgnoreEmbeddedTextures, true)]
	[InlineData(false, ModelLoadFlags.IgnoreTextures, true)]
	public void ShouldIgnoreTexture_RespectsOriginAndFlags(
		bool external,
		ModelLoadFlags flags,
		bool expected)
	{
		Assert.Equal(expected, GltfLoader.ShouldIgnoreTexture(external, flags));
	}

	[Fact]
	public void None_UsesWriteOnlyBuffers()
	{
		Assert.Equal(BufferUsage.WriteOnly, GltfLoader.GetBufferUsage(ModelLoadFlags.None));
	}

	[Fact]
	public void ReadableBuffers_AllowsGetDataBuffers()
	{
		Assert.Equal(
			BufferUsage.None,
			GltfLoader.GetBufferUsage(ModelLoadFlags.ReadableBuffers));
	}

	[Fact]
	public void KeepSourceGeometry_DoesNotChangeBufferUsage()
	{
		Assert.Equal(
			BufferUsage.WriteOnly,
			GltfLoader.GetBufferUsage(ModelLoadFlags.KeepSourceGeometry));
	}
}
