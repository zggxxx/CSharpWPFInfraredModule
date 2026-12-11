using Step4_SerialPort.Common;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Step4_SerialPort.Service
{
	public interface ICommunicationService
	{
		IProgress<Result> OnRawDataReceived { get;set; }
		IProgress<bool> OnConnectionStatusChanged { get;set; }
		IProgress<byte[]> OnFrameSent { get;set; }
		void Connect(TransportConfig config);
		void Disconnect();
		Task SendCommand(string currentCommandType, byte slaveId,object data);
		Task SendRawBytes(byte[] frame);
	}
}
