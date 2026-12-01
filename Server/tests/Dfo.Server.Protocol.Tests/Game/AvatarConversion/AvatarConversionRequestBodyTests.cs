using Dfo.Server.Data.Inventory;
using Dfo.Server.Protocol.Game.AvatarConversion;

namespace Dfo.Server.Protocol.Tests.Game.AvatarConversion;

[Trait("Category", "Unit")]
public sealed class AvatarConversionRequestBodyTests
{
    private const string SixMaterials = "00000000B0890D060100B0890D060300D3890D060200B0890D060400D3890D060500D3890D060400";
    private const string OneMaterial = "01000700D7890D060400";

    [Fact]
    public void Six_material_request_preserves_wire_order_and_option()
    {
        var result = Assert.IsType<AvatarConversionInput>(AvatarConversionRequestBody.Decode(Convert.FromHexString(SixMaterials)));
        Assert.Equal(0, result.Mode);
        Assert.Equal(4, result.Ability);
        Assert.Equal(new[] { (0, 101550512), (1, 101550512), (3, 101550547), (2, 101550512), (4, 101550547), (5, 101550547) },
            result.Materials.Select(material => (material.Slot.Index, material.TemplateId)));
    }

    [Fact]
    public void One_material_request_preserves_slot_template_and_option()
    {
        var result = Assert.IsType<AvatarConversionInput>(AvatarConversionRequestBody.Decode(Convert.FromHexString(OneMaterial)));
        Assert.Equal(1, result.Mode);
        Assert.Equal(4, result.Ability);
        var material = Assert.Single(result.Materials);
        Assert.Equal(7, material.Slot.Index);
        Assert.Equal(101550551, material.TemplateId);
    }

    [Theory]
    [InlineData("")]
    [InlineData("0000")]
    [InlineData("02000700D7890D060400")]
    [InlineData("01000700D7890D06")]
    [InlineData("01000700D7890D06040000")]
    [InlineData("0100FFFFD7890D060400")]
    [InlineData("01000700000000000400")]
    [InlineData("00000000B0890D060000B0890D060300D3890D060200B0890D060400D3890D060500D3890D060400")]
    public void Invalid_body_is_rejected(string hex)
        => Assert.Null(AvatarConversionRequestBody.Decode(Convert.FromHexString(hex)));
}
