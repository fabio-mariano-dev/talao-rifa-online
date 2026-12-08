using QRCoder;

namespace Talao.Core.Pix;

public static class PixQrCode
{
    /// <summary>Renders the payload as a self-contained SVG document.</summary>
    public static string ToSvg(string payload)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(payload, QRCodeGenerator.ECCLevel.M);
        var svg = new SvgQRCode(data);
        return svg.GetGraphic(new System.Drawing.Size(240, 240), "#1c1b19", "#ffffff",
            drawQuietZones: true, sizingMode: SvgQRCode.SizingMode.ViewBoxAttribute);
    }
}
