using Step4_SerialPort.Service;
using Step4_SerialPort.Service.Impl;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Step4_SerialPort.Common
{
	public class CommunicationServiceFactory
	{
		public ICommunicationService Create(AppConfig appConfig)
		{
			if (appConfig.TransportConfig is ModbusRTUTransportConfig) 
			{
				var transport = new SerialTransport();
				var parser = new ModbusRTUParser();
				return new ModbusRTUService(transport, parser);
			}
			else if(appConfig.TransportConfig is ModbusTCPTransportConfig)
			{
				var transport = new TcpTransport();
				var parser = new ModbusTCPParser();
				return new ModbusTCPService(transport,parser);
			}
			throw new NotSupportedException("不支持的通信协议类型");
		}
	}
}
