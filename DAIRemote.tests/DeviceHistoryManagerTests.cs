namespace DAIRemote.Tests
{
    using UDPServerManager;
    using Xunit;

    public class DeviceHistoryManagerTests
    {
        [Fact]
        public void BlockMovesDeviceFromAllowedToBlocked()
        {
            string folder = Directory.CreateTempSubdirectory().FullName;
            try
            {
                var devices = new DeviceHistoryManager(folder);
                devices.SaveDeviceHistory("10.0.0.2", "phone");
                devices.BlockDevice("10.0.0.2", "phone");

                Assert.False(devices.SearchDeviceHistory("10.0.0.2"));
                Assert.True(devices.IsDeviceBlocked("10.0.0.2"));
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }
    }
}