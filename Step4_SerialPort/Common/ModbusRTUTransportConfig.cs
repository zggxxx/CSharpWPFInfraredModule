using System;
using System.Collections.Generic;
using System.IO.Ports;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Step4_SerialPort.Common
{
	public class ModbusRTUTransportConfig:TransportConfig
	{
		public string PortName {  get; set; }
		public BaudRatesEnum BaudRates { get; set; } = BaudRatesEnum.BR_115200;
		public Parity Parity { get; set; } = Parity.None;
		public StopBits StopBits { get; set; } = StopBits.One;
		public int DataBits { get; set; } = 8;
		public Handshake Handshake { get; set; } = Handshake.None;
		public int ReadTimeout { get; set; } = 500;
		public int WriteTimeout { get; set; } = 500;
	}
}
