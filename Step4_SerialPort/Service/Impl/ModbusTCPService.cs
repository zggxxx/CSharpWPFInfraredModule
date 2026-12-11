using Step4_SerialPort.Common;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Step4_SerialPort.Service.Impl
{
	public class ModbusTCPService : ICommunicationService
	{
		private readonly ITransport _transport;
		private readonly IModbusParser _modbusParser;
		public ModbusTCPService(ITransport transport,IModbusParser modbusParser)
		{
			_transport = transport;
			_modbusParser = modbusParser;
		}

		public IProgress<Result> OnRawDataReceived { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }
		public IProgress<bool> OnConnectionStatusChanged { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }
		public IProgress<byte[]> OnFrameSent { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }

		public void Connect(TransportConfig config)
		{
			throw new NotImplementedException();
		}

		public void Disconnect()
		{
			throw new NotImplementedException();
		}

		public Task SendCommand(string currentCommandType, byte slaveId, object data)
		{
			throw new NotImplementedException();
		}

		public Task SendRawBytes(byte[] frame)
		{
			throw new NotImplementedException();
		}
	}
}
