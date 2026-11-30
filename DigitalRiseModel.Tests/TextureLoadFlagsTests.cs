using DigitalRiseModel.Gltf;
using Microsoft.Xna.Framework.Graphics;

namespace DigitalRiseModel.Tests;

public sealed class TextureLoadFlagsTests
{
	[Theory]
	[InlineData(ModelLoadFlags.None, true)]
	[InlineData(ModelLoadFlags.IgnoreExternalTextures, false)]
	[InlineData(ModelLoadFlags.IgnoreEmbeddedTextures, true)]
	[InlineData(ModelLoadFlags.IgnoreTextures, false)]
	[InlineData(ModelLoadFlags.EnsureUVs, true)]
	[InlineData(ModelLoadFlags.ReadableBuffers, true)]
	public void ExternalModel_TextureIsRequestedOnlyWhenAllowed(
		ModelLoadFlags flags,
		bool expectLoaded)
	{
		DrMaterial material = LoadSingleMaterial("textured-external.gltf", flags, out int requests);

		Assert.Equal(expectLoaded ? 1 : 0, requests);
		Assert.NotNull(material.BaseColorTexture);
		Assert.Equal(expectLoaded, material.BaseColorTexture!.Texture is not null);
	}

	[Theory]
	[InlineData(ModelLoadFlags.None, true)]
	[InlineData(ModelLoadFlags.IgnoreExternalTextures, true)]
	[InlineData(ModelLoadFlags.IgnoreEmbeddedTextures, false)]
	[InlineData(ModelLoadFlags.IgnoreTextures, false)]
	[InlineData(ModelLoadFlags.EnsureUVs, true)]
	public void EmbeddedModel_TextureIsRequestedOnlyWhenAllowed(
		ModelLoadFlags flags,
		bool expectLoaded)
	{
		DrMaterial material = LoadSingleMaterial("textured-embedded.gltf", flags, out int requests);

		Assert.Equal(expectLoaded ? 1 : 0, requests);
		Assert.NotNull(material.BaseColorTexture);
		Assert.Equal(expectLoaded, material.BaseColorTexture!.Texture is not null);
	}

	[Fact]
	public void IgnoredTexture_StillKeepsTextureInfoMetadata()
	{
		DrMaterial material = LoadSingleMaterial(
			"textured-external.gltf",
			ModelLoadFlags.IgnoreTextures,
			out _);

		DrTextureInfo info = Assert.IsType<DrTextureInfo>(material.BaseColorTexture);
		Assert.Equal(0, info.TextureIndex);
		Assert.Null(info.Texture);
	}

	[Fact]
	public void NoTextureProvider_LeavesTextureNull()
	{
		GltfLoader.LoadDataOnly(
			TestDataPath("textured-external.gltf"),
			out DrMaterial[] materials,
			textureProvider: null);

		DrMaterial material = Assert.Single(materials);
		Assert.NotNull(material.BaseColorTexture);
		Assert.Null(material.BaseColorTexture!.Texture);
	}

	private static DrMaterial LoadSingleMaterial(
		string fileName,
		ModelLoadFlags flags,
		out int requests)
	{
		int requestCount = 0;

		GltfLoader.LoadDataOnly(
			TestDataPath(fileName),
			out DrMaterial[] materials,
			flags: flags,
			textureProvider: index =>
			{
				requestCount++;
				return StubTexture();
			});

		requests = requestCount;
		return Assert.Single(materials);
	}

	/// <summary>
	/// Returns a texture object without a graphics device. The tests only check whether it is
	/// assigned, never use it, so an uninitialized instance is enough.
	/// </summary>
	private static Texture2D StubTexture()
	{
		return (Texture2D)System.Runtime.CompilerServices.RuntimeHelpers
			.GetUninitializedObject(typeof(Texture2D));
	}

	private static string TestDataPath(string fileName)
	{
		return Path.Combine(AppContext.BaseDirectory, "TestData", fileName);
	}
}
