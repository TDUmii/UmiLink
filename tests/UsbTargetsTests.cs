using UmiLink;

namespace UmiLink.Tests;

public class UsbTargetsTests
{
    private const string Tablet="TABLET_01 device product:yeti_10_row_wifi model:Lenovo_YB1_X90F device:yeti transport_id:2\n";
    private const string Phone="testPhone device product:example model:Phone device:example transport_id:3\n";
    private const string Other="WiFiAdb device model:Phone transport_id:5\n"+
        "192.0.2.1:5555 device model:Lenovo_YB1_X90F device:yeti transport_id:6\n"+
        "emulator-5554 device model:Phone transport_id:7\n";
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TabletAndPhoneUseSeparatePhysicalRoutesRegardlessOfOrder(bool reverse)
    {
        var list=Other+(reverse?Tablet+Phone:Phone+Tablet);
        var t=UsbTargets.Select(list,["TESTPHONE","TABLET_01","192.0.2.1:5555","emulator-5554"]);
        Assert.Equal("3",t.Phone?.Transport);Assert.Equal("2",t.Tablet?.Transport);
        Assert.False(t.Multiple);
    }

    [Fact] public void ATabletNeverReceivesPhoneSetupOrReverse()
    {
        var t=UsbTargets.Select(Other+Tablet,["TABLET_01"]);
        Assert.Null(t.Phone);Assert.NotNull(t.Tablet);
        var a=UsbTargets.Select(Tablet+Phone.Replace(" device "," unauthorized "),["TABLET_01","testPhone"]);
        Assert.Null(a.Phone);Assert.NotNull(a.Tablet);Assert.True(a.Unauthorized);
    }

    [Fact] public void AmbiguousPhonesDoNotDisableAnUnambiguousTablet()
    {
        var t=UsbTargets.Select(Tablet+Phone+Phone.Replace("testPhone","otherPhone").Replace("id:3","id:4"),
            ["TABLET_01","otherPhone","testPhone"]);
        Assert.Null(t.Phone);Assert.True(t.Multiple);Assert.Equal("2",t.Tablet?.Transport);
    }

    [Fact] public void AmbiguousTabletOrTransportCannotBeSelected()
    {
        var list=Tablet+Tablet.Replace("TABLET_01","TABLET_02").Replace("id:2","id:8");
        Assert.Null(UsbTargets.Select(list,["TABLET_01","TABLET_02"]).Tablet);
        Assert.Null(UsbTargets.Select(Tablet+Phone.Replace("id:3","id:2"),["TABLET_01","testPhone"]).Tablet);
        Assert.Null(UsbTargets.Select(Tablet+Tablet,["TABLET_01"]).Tablet);
        Assert.Null(UsbTargets.Select(Tablet.Replace("id:2","id:2 extra transport_id:3"),["TABLET_01"]).Tablet);
        Assert.Null(UsbTargets.Select(Other,[]).Phone);
    }

    [Fact] public void ReverseRouteMustMatchBothEnds()
    {
        Assert.True(UsbTools.HasRoute("(reverse) tcp:42761 tcp:42761\n"));
        Assert.False(UsbTools.HasRoute("(reverse) tcp:42762 tcp:42761\n"));
        Assert.Throws<IOException>(()=>UsbTools.HasRoute("(reverse) tcp:42761 tcp:42763\n"));
    }
}
