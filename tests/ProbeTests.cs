namespace TaskbarLogiBattery.Tests
{
    static class ProbeTests
    {
        public static void All()
        {
            Runner.Test("listen: a device is named by its hexadecimal vendor id, with or without a product id", () =>
            {
                ushort vid, pid;
                bool anyPid;
                Runner.True(Probe.ParseId("0A12:1004", out vid, out pid, out anyPid), "vid:pid");
                Runner.Equal((ushort)0x0A12, vid, "vid");
                Runner.Equal((ushort)0x1004, pid, "pid");
                Runner.True(!anyPid, "one product");

                Runner.True(Probe.ParseId("046d", out vid, out pid, out anyPid), "vid only, lower case");
                Runner.Equal((ushort)0x046D, vid, "vid");
                Runner.True(anyPid, "every product of the vendor");

                foreach (string bad in new[] { "", null, "xyz", "0A12:", ":1004", "0A12:1004:1", "12345", "0A12:zz", "0x0A12" })
                    Runner.True(!Probe.ParseId(bad, out vid, out pid, out anyPid), "rejected: " + (bad ?? "null"));
            });
        }
    }
}
