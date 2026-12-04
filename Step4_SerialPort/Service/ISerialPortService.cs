using Step4_SerialPort.Common;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Step4_SerialPort.Service
{
	public interface ISerialPortService
	{
		IProgress<bool> OnConnectionChanged { get; set; }
		IProgress<byte[]> HandleFrame { get; set; }
		void Start(string portName, BaudRatesEnum baudRates, int dataBits, System.IO.Ports.StopBits stopBits, System.IO.Ports.Parity parity, System.IO.Ports.Handshake handshake);
		void Close();
		void TriggerReconnect();
		void Send(byte[] frame);
		bool IsOpen();
		void ClearRxBuffer();
		void DiscardInBuffer();
		void DiscardOutBuffer();
		bool ValidateResponse(byte[] frame);
		byte[] BuildReadFrame(byte slaveId,ushort registerAddr,ushort count);
		byte[] BuildSingleWriteFrame(byte slaveId,ushort registerAddr,ushort value);
		byte[] BuildMultipleWriteFrame(byte slaveId,ushort registerAddr, ushort[] values);
	}
}
