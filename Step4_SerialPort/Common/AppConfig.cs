using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace Step4_SerialPort.Common
{
	public class AppConfig
	{
		public ServiceTypeEnum CurrentType { get; set; } = ServiceTypeEnum.ModbusRTU;
		[JsonIgnore]
		public TransportConfig TransportConfig { get; set; }
		public ModbusRTUTransportConfig RTUTransportConfig { get; set; } = new ModbusRTUTransportConfig();
		public ModbusTCPTransportConfig TCPTransportConfig { get; set; } = new ModbusTCPTransportConfig();
		public void BuildTransportConfig() 
		{

			if (ServiceTypeEnum.ModbusRTU.Equals(CurrentType))
			{
				RTUTransportConfig ??= new ModbusRTUTransportConfig();
				TransportConfig = new ModbusRTUTransportConfig()
				{
					PortName = RTUTransportConfig.PortName,
					BaudRates = RTUTransportConfig.BaudRates,
					DataBits = RTUTransportConfig.DataBits,
					StopBits = RTUTransportConfig.StopBits,
					Parity = RTUTransportConfig.Parity,
					Handshake = RTUTransportConfig.Handshake,
					ReadTimeout = RTUTransportConfig.ReadTimeout,
					WriteTimeout = RTUTransportConfig.WriteTimeout
				};
			}
			else if (ServiceTypeEnum.ModbusTCP.Equals(CurrentType))
			{
				TCPTransportConfig ??= new ModbusTCPTransportConfig();
				TransportConfig = new ModbusTCPTransportConfig();
			}
		}
		public void SyncToRawConfig()
		{
			if (TransportConfig == null) return;
			if(TransportConfig is ModbusRTUTransportConfig rtuConfig)
			{
				CurrentType = ServiceTypeEnum.ModbusRTU;
				RTUTransportConfig.PortName = rtuConfig.PortName;
				RTUTransportConfig.BaudRates = rtuConfig.BaudRates;
				RTUTransportConfig.DataBits =  rtuConfig.DataBits;
				RTUTransportConfig.Parity = rtuConfig.Parity;
				RTUTransportConfig.StopBits = rtuConfig.StopBits;
				RTUTransportConfig.Handshake = rtuConfig.Handshake;
				RTUTransportConfig.ReadTimeout = rtuConfig.ReadTimeout;
				RTUTransportConfig.WriteTimeout = rtuConfig.WriteTimeout;
			}
			else if(TransportConfig is ModbusTCPTransportConfig tcpConfig)
			{
				CurrentType = ServiceTypeEnum.ModbusTCP;
				TCPTransportConfig.Port = tcpConfig.Port;
				TCPTransportConfig.IPAddr = tcpConfig.IPAddr;
			}
		}
	}
	public enum ServiceTypeEnum
	{
		ModbusRTU,
		ModbusTCP
	}
}
