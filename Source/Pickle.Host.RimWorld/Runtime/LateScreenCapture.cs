using System;
using System.Threading.Tasks;
using RimWorks.Pickle.Hosting;

namespace RimWorks.Pickle.Runtime;

internal sealed class LateScreenCapture : IScreenCapture {
  private readonly IScreenCapture host;
  private readonly int frames;

  public LateScreenCapture(IScreenCapture host, int frames) {
    this.host = host;
    this.frames = frames;
  }

  public bool Reported { get; private set; }

  public bool IsFading => host.IsFading;

  public void CaptureScreenshot(string filePath, Action written) {
    host.CaptureScreenshot(filePath, () => _ = ReportLater(written));
  }

  public void CaptureFrame(string filePath, int maxWidth) {
    host.CaptureFrame(filePath, maxWidth);
  }

  public void ReleaseFrames() {
    host.ReleaseFrames();
  }

  private async Task ReportLater(Action written) {
    await PickleDriver.Instance.WaitFrames(frames);
    Reported = true;
    written();
  }
}
