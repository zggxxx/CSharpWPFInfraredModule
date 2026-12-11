using Step4_SerialPort.Common;
using System;
using System.Collections.Generic;
using System.IO.Ports;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Step4_SerialPort.Service.Impl
{
	public class SerialTransport : ITransport,IDisposable
	{
		private SerialPort _serialPort;
		private readonly object _lockObj = new object();
		private bool _disposed = false;

		public event Action<byte[]> OnDataReceived;
		public SerialTransport()
		{
			_serialPort = new SerialPort();
		}
		public void Close()
		{
			lock (_lockObj)
			{
				if (_serialPort != null)
				{
					_serialPort.DataReceived -= _serialPort_DataReceived;
					if (_serialPort.IsOpen)
					{
						try
						{
							_serialPort.DiscardInBuffer();
							_serialPort.DiscardOutBuffer();
							_serialPort.Close();
						}
						catch (Exception)
						{
						}
					}
				}
			}
		}

		public void Open(TransportConfig transportConfig)
		{
			if (transportConfig == null) throw new ArgumentNullException("缺少必要的配置");
			if (transportConfig is not ModbusRTUTransportConfig rtuConfig) throw new ArgumentException("配置类型必须为ModbusRTUTransportConfig");
			ModbusRTUTransportConfig config = (ModbusRTUTransportConfig)transportConfig;
			if (string.IsNullOrEmpty(config.PortName)) throw new ArgumentNullException("串口不能为空");
			lock (_lockObj)
			{
				if(_disposed || _serialPort == null)
				{
					_serialPort?.Dispose();
					_serialPort = new SerialPort();
					_disposed = false;
				}

				if (_serialPort.IsOpen) return;

				_serialPort.DataReceived -= _serialPort_DataReceived;

				_serialPort.BaudRate = (int)config.BaudRates;
				_serialPort.PortName = config.PortName;
				_serialPort.Parity = config.Parity;
				_serialPort.StopBits = config.StopBits;
				_serialPort.DataBits = config.DataBits;
				_serialPort.Handshake = config.Handshake;
				_serialPort.WriteTimeout = config.WriteTimeout;
				_serialPort.ReadTimeout = config.ReadTimeout;

				_serialPort.Open();
				_serialPort.DiscardInBuffer();
				_serialPort.DiscardOutBuffer();
				_serialPort.DataReceived += _serialPort_DataReceived;
			}
		}

		private void _serialPort_DataReceived(object sender, SerialDataReceivedEventArgs e)
		{
			if (_disposed || _serialPort == null) return;
			try
			{
				var sp = (SerialPort)sender;
				if (sp == null || !sp.IsOpen) return;
				byte[] tmp = new byte[sp.BytesToRead];
				int n = sp.Read(tmp,0,tmp.Length);
				if (n <= 0) return;
				if (n < tmp.Length) Array.Resize(ref tmp, n);

				OnDataReceived?.Invoke(tmp);
			}
			catch (ObjectDisposedException) 
			{

			}
			catch (InvalidOperationException) 
			{

			}
			catch (Exception)
			{

			}
		}

		public bool IsOpen()
		{
			return !_disposed && _serialPort.IsOpen; 
		}
		public void Write(byte[] frame)
		{
			bool isOpen = false;
			lock (_lockObj)
			{
				if (_disposed || _serialPort == null) throw new ObjectDisposedException(nameof(SerialPort),"串口资源已释放，无法发送数据！");

				if (!_serialPort.IsOpen) throw new InvalidOperationException("串口未打开，无法发送数据！");

				isOpen = true;
			}
			if (isOpen)
			{
				try
				{
					_serialPort.Write(frame,0,frame.Length);
				}
				catch (Exception ex)
				{
					throw new Exception($"发送失败，底层通信异常：{ex.Message}",ex);
				}
			}
		}

		public void Dispose()
		{
			Dispose(true);
			GC.SuppressFinalize(this);
		}

		protected virtual void Dispose(bool disposing)
		{
			lock (_lockObj)
			{
				if (_disposed) return;
				if (disposing)
				{
					Close();
					if (_serialPort != null)
					{
						try
						{
							_serialPort.Dispose();
						}
						catch (Exception ex)
						{

						}
						finally
						{
							_serialPort = null;
						}
					}
				}
				_disposed = true;
			}
		}
	}
}
