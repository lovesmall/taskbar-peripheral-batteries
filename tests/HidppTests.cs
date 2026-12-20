namespace TaskbarLogiBattery.Tests
{
    // Replies are told apart by device, feature and function | software id. The old app (TaskbarLogiBattery)
    // and this one may run at the same time and both see every reply.
    static class HidppTests
    {
        public static void All()
        {
            Runner.Test("hid++: this app's software id differs from the old app's, and --dev has its own", () =>
            {
                Runner.True(HidppEndpoint.SoftwareId != HidppEndpoint.LegacySoftwareId, "not the old app's id");
                Runner.True(HidppEndpoint.SoftwareId >= 1 && HidppEndpoint.SoftwareId <= 15, "fits in four bits and is not 0, which marks events");
                Runner.Equal((byte)0x0D, HidppEndpoint.SoftwareId, "installed copy");
                Runner.Equal((byte)0x1D, HidppEndpoint.FunctionByte(1), "function 1");
                Runner.Equal((byte)0xFD, HidppEndpoint.FunctionByte(15), "function 15");
            });

            Runner.Test("hid++: a reply is matched by device, feature and function", () =>
            {
                byte[] key = { 2, 6, HidppEndpoint.FunctionByte(1) };
                HidppReply ok = HidppEndpoint.Match(Report(0x11, 2, 6, HidppEndpoint.FunctionByte(1), 56, 8, 0), key);
                Runner.True(ok != null && ok.Ok, "our reply");
                Runner.Equal((byte)56, ok[4], "first parameter");

                Runner.True(HidppEndpoint.Match(Report(0x11, 1, 6, HidppEndpoint.FunctionByte(1), 56), key) == null, "other device");
                Runner.True(HidppEndpoint.Match(Report(0x11, 2, 7, HidppEndpoint.FunctionByte(1), 56), key) == null, "other feature");
                Runner.True(HidppEndpoint.Match(Report(0x11, 2, 6, HidppEndpoint.FunctionByte(0), 56), key) == null, "other function");
                Runner.True(HidppEndpoint.Match(Report(0x11, 2, 6, 0x10, 56), key) == null, "an event (software id 0)");
                Runner.True(HidppEndpoint.Match(new byte[] { 0x11, 2, 6 }, key) == null, "too short");
                Runner.True(HidppEndpoint.Match(null, key) == null, "no report");
            });

            Runner.Test("hid++: errors for the request are matched too", () =>
            {
                byte[] key = { 2, 6, HidppEndpoint.FunctionByte(1) };
                HidppReply e2 = HidppEndpoint.Match(Report(0x11, 2, 0xFF, 6, HidppEndpoint.FunctionByte(1), 5), key);
                Runner.True(e2 != null && !e2.Ok, "HID++ 2.0 error");
                Runner.Equal(5, e2.Error, "error code");
                HidppReply e1 = HidppEndpoint.Match(Report(0x10, 2, 0x8F, 6, HidppEndpoint.FunctionByte(1), 9, 0), key);
                Runner.Equal(0x109, e1.Error, "HID++ 1.0 error code");
                Runner.True(HidppEndpoint.Match(Report(0x11, 2, 0xFF, 7, HidppEndpoint.FunctionByte(1), 5), key) == null, "error for another feature");
            });

            Runner.Test("hid++: scenario - the old app asks the same device something else at the same moment", () =>
            {
                // Both look up a feature index on device 2 (feature 0, function 0). This app asks for the battery
                // feature, the old app for the device name; the device answers both, and both programs see both.
                byte[] ours = { 2, 0, HidppEndpoint.FunctionByte(0) };
                byte oldFunction = (byte)(0 << 4 | HidppEndpoint.LegacySoftwareId);
                byte[] answerToOldApp = Report(0x11, 2, 0, oldFunction, 3, 0, 0);     // "the device name is feature 3"
                byte[] answerToUs = Report(0x11, 2, 0, HidppEndpoint.FunctionByte(0), 6, 0, 0);   // "the battery is feature 6"

                Runner.True(HidppEndpoint.Match(answerToOldApp, ours) == null, "the old app's answer is not taken for ours");
                HidppReply reply = HidppEndpoint.Match(answerToUs, ours);
                Runner.True(reply != null, "our answer arrives");
                Runner.Equal((byte)6, reply[4], "battery feature index");
            });
        }

        static byte[] Report(params byte[] start)
        {
            var r = new byte[start[0] == 0x10 ? 7 : 20];
            System.Array.Copy(start, r, start.Length);
            return r;
        }
    }
}
