using Step4_SerialPort.Common;
using Step4_SerialPort.Service;
using Step4_SerialPort.Service.Impl;

namespace TestProject1
{
	public class UnitTest1
	{
		[Fact]
		public void TransportConfig_ToString_Test()
		{
			ModbusRTUTransportConfig transportConfig = new ModbusRTUTransportConfig();
			var str = transportConfig.ToString();
			Assert.NotEmpty(str);
		}
		[Fact]
		public void SeialTransport_Open_Test()
		{
			ITransport serialTransport = new SerialTransport();
			serialTransport.Open(null);
			Assert.NotNull(serialTransport);
		}
		
	}
}