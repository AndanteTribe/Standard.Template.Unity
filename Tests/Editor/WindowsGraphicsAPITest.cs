using NUnit.Framework;
using UnityEditor;
using UnityEngine.Rendering;

class WindowsGraphicsAPITest
{
	// [Ignore] pending UUM-147208: upm-ci opens the template project version-less and without
	// -cloneFromTemplate, which trips the pre-6.1 upgrade migration and disables Auto Graphics API
	// (pinning Direct3D11). Real project creation via Hub is unaffected. Re-enable with the engine fix.
	[Test]
	[Ignore("UUM-147208: version-less headless open disables Auto Graphics API")]
	public void WindowsUsesAutomaticGraphicsAPIs()
	{
		Assert.IsTrue(PlayerSettings.GetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64),
			"Auto Graphics API for Windows is disabled; new projects from this template must keep it enabled.");
	}

	[Test]
	[Ignore("UUM-147208: version-less headless open forces Direct3D11")]
	public void WindowsDefaultsToDirect3D12()
	{
		GraphicsDeviceType[] apis = PlayerSettings.GetGraphicsAPIs(BuildTarget.StandaloneWindows64);
		Assert.AreEqual(GraphicsDeviceType.Direct3D12, apis[0],
			"First Windows graphics API is not Direct3D12; new projects from this template must default to DX12.");
	}
}
