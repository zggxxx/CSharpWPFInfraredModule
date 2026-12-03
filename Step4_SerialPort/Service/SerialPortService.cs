using Step4_SerialPort.Common;
using Step4_SerialPort.Common.Utils;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Ports;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;

namespace Step4_SerialPort.Service
{
	public class SerialPortService
	{
		private readonly SerialPort _serialPort = new SerialPort();
		private readonly List<byte> _rxBuffer = new List<byte>();
		private static volatile SerialPortService _instance;
		private static readonly object _lockObject =new object();
		private static readonly object _reconnectLock = new object();
		private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();

		private string _currentPortName;
		private BaudRatesEnum _currentBaudRates;
		private CancellationTokenSource _reconnectCts;
		private bool _isReconnecting = false;
		private int _reconnectCount = 0;

		public IProgress<bool> OnConnectionChanged;

		public IProgress<byte[]> HandleFrame { get;set; }
		public SerialPortService() {
		}
		public static SerialPortService GetInstance() 
		{
			if(_instance == null)
			{
				lock(_lockObject){
					_instance ??= new SerialPortService();
				}
			}
			return _instance;
		}
		public byte[] BuildReadFrame(byte slaveId ,ushort registerAddr, ushort cout)
		{
			byte[] frame = new byte[8];
			frame[0] = slaveId;
			frame[1] = 0x03;
			frame[2] = (byte)(registerAddr >> 8);
			frame[3] = (byte)(registerAddr & 0xFF);
			frame[4] = (byte)(cout >> 8);
			frame[5] = (byte)(cout & 0xFF);
			int crc = CRC16.CRC(frame.Take(6).ToArray());
			frame[6] = (byte)(crc & 0xFF);
			frame[7] = (byte)((crc >> 8 )& 0xFF);
			return frame;
		}
		public byte[] BuildSingleWriteFrame(byte slaveId,ushort registerAddr,ushort value)
		{
			byte[] frame = new byte[8];
			frame[0] = slaveId;
			frame[1] = 0x06;
			frame[2] = (byte)(registerAddr >> 8);
			frame[3] = (byte)(registerAddr & 0xFF);
			frame[4] = (byte)(value >> 8);
			frame[5] = (byte)(value & 0xFF);
			int crc = CRC16.CRC(frame.Take(6).ToArray());
			frame[6] = (byte)(crc & 0xFF);
			frame[7] = (byte)((crc >> 8)&0xFF);
			return frame;
		}
		public byte[] BuildMultipleWriteFrame(byte slaveId, ushort registerAddr, ushort[] values)
		{
			int total = 9 + values.Length * 2;
			byte[] frame = new byte[total];
			frame[0] = slaveId;
			frame[1] = 0x10;
			frame[2] = (byte)(registerAddr >> 8);
			frame[3] = (byte)(registerAddr & 0xFF);
			frame[4] = (byte)(values.Length >> 8);
			frame[5] = (byte)(values.Length & 0xFF);
			frame[6] = (byte)(values.Length * 2);
			for (int i = 0; i < values.Length; i++)
			{
				frame[7 + i*2] = (byte)(values[i] >> 8);
				frame[7 + i*2 + 1] = (byte)(values[i] & 0xFF);
			}
			int crc = CRC16.CRC(frame.Take(total-2).ToArray());
			frame[total - 2] = (byte)(crc & 0xFF);
			frame[total - 1] = (byte)((crc >> 8) & 0xFF);
			return frame;
		}
		
		public bool ValidateResponse(byte[] frame)
		{
			if (frame == null || frame.Length < 5) return false;
			int crc = CRC16.CRC(frame.Take(frame.Length - 2).ToArray());
			byte low =(byte)(crc & 0xFF);
			byte high =(byte)(crc >> 8);
			return frame[frame.Length - 2] == low && frame[frame.Length - 1] == high;
		}
		
		public void Start(string portName,
			BaudRatesEnum baudRates = BaudRatesEnum.BR_115200,
			int dataBits = 8,
			StopBits stopBits = StopBits.One,
			Parity parity = Parity.None,
			Handshake handshake = Handshake.None,
			int readTimeout = 500,
			int writeTimeout = 500)
		{
			_currentPortName = portName;
			_currentBaudRates = baudRates;
			if(_serialPort != null && !_serialPort.IsOpen)
			{
				_serialPort.DataReceived -= _serialPort_DataReceived;
				_serialPort.PortName = portName;
				_serialPort.BaudRate = (int)baudRates;
				_serialPort.DataBits = dataBits;
				_serialPort.Parity = parity;
				_serialPort.StopBits = stopBits;
				_serialPort.Parity = parity;
				_serialPort.Handshake = handshake;
				_serialPort.ReadTimeout = readTimeout;
				_serialPort.WriteTimeout = writeTimeout;
				_serialPort.Open();
				_serialPort.DiscardInBuffer();
				_serialPort.DiscardOutBuffer();
				_serialPort.DataReceived += _serialPort_DataReceived;
				Interlocked.Exchange(ref _reconnectCount,0);
				OnConnectionChanged?.Report(true);
			}
		}
		public void TriggerReconnect()
		{
			CancellationToken localToken;
			lock (_reconnectLock)
			{
				if (_isReconnecting) return;
				_isReconnecting = true;


				_reconnectCts?.Cancel();
				_reconnectCts?.Dispose();

				_reconnectCts = new CancellationTokenSource();
				localToken = _reconnectCts.Token;
			}

			OnConnectionChanged?.Report(false);

			Task.Run(async () =>
			{
				try
				{
					while (!localToken.IsCancellationRequested)
					{
						try
						{
							if (_serialPort.IsOpen) _serialPort.Close();
							int currentCount = Volatile.Read(ref _reconnectCount);
							int waitSeconds = (int)Math.Pow(2, currentCount);
							if (waitSeconds > 30) waitSeconds = 30;
							Logger.Warn($"串口断开，尝试第 {currentCount + 1}，等待 {waitSeconds}秒...");
							await Task.Delay(waitSeconds * 1000, localToken);
							_serialPort.PortName = _currentPortName;
							_serialPort.BaudRate = (int)_currentBaudRates;
							_serialPort.DataReceived -= _serialPort_DataReceived;
							_serialPort.Open();
							_serialPort.DataReceived += _serialPort_DataReceived;
							OnConnectionChanged?.Report(true);
							Logger.Info($"串口 {_currentPortName} 重连成功！");
							lock (_reconnectLock)
							{
								_isReconnecting = false;
							}
							Interlocked.Exchange(ref _reconnectCount, 0);
							break;
						}
						catch (OperationCanceledException)
						{
							Logger.Info("重连已被用户取消。");
							break;
						}
						catch (Exception ex)
						{
							Interlocked.Increment(ref _reconnectCount);
							Logger.Error($"重连失败：{ex.Message}");
						}
					}
				}
				finally
				{
					// ★ 无论成功、取消、还是崩溃，最终都必须把状态复位！
					lock (_reconnectLock)
					{
						_isReconnecting = false;
					}
					Logger.Info("重连任务已结束，状态机已复位。");
				}
			},localToken);

		}
		public void Close()
		{
			_reconnectCts?.Cancel();
			_reconnectCts?.Dispose();
			_reconnectCts = null;
			lock (_reconnectLock)
			{
				_isReconnecting = false;
			}
			if (_serialPort != null) 
			{
				if (_serialPort.IsOpen)
				{
					try
					{
						_serialPort.DiscardInBuffer();
						_serialPort.DiscardOutBuffer();
					}
					catch
					{	
					}
					_serialPort.DataReceived -= _serialPort_DataReceived;
					_serialPort.Close();
				}
			}
			ClearRxBuffer();
		}
		public void ClearRxBuffer()
		{
			lock (_rxBuffer)
			{
				_rxBuffer.Clear();
			}
		}
		public void DiscardOutBuffer() 
		{
			_serialPort.DiscardOutBuffer();
		}
		public void DiscardInBuffer() 
		{
			_serialPort.DiscardInBuffer();
		}
		public bool IsOpen()
		{
			return _serialPort.IsOpen;
		}
		public void Send(byte[] frame)
		{
			if (!_serialPort.IsOpen)
			{
				throw new InvalidOperationException("串口未打开，无法发送数据！");
			}
			try
			{
				_serialPort.Write(frame, 0, frame.Length);
			}
			catch (Exception ex)
			{

				throw new Exception($"发送失败，底层通信异常：{ex.Message}", ex);
			}
		}
		private void _serialPort_DataReceived(object sender, SerialDataReceivedEventArgs e)
		{
			try
			{
				var sp = (SerialPort)sender;
				if (sp == null || !sp.IsOpen) return;
				byte[] tmp = new byte[sp.BytesToRead];
				int n = sp.Read(tmp, 0, tmp.Length);
				if (n <= 0) return;
				lock (_rxBuffer)
				{
					_rxBuffer.AddRange(tmp);
					while (_rxBuffer.Count >= 2)
					{
						int validateFrameIndex = -1;
						for (int i = 0; i <= _rxBuffer.Count - 2; i++)
						{
							byte addr = _rxBuffer[i];
							byte functionCode = _rxBuffer[i + 1];
							bool isAddressValid = (addr >= 0x01 && addr <= 0xF7);
							bool isFunctionCodeValid = (functionCode == 0x03 || functionCode == 0x06 || functionCode == 0x10 || (functionCode & 0x80) != 0);
							if (isAddressValid && isFunctionCodeValid)
							{
								validateFrameIndex = i;
								break;
							}
						}
						if (validateFrameIndex == -1)
						{
							_rxBuffer.Clear();
							break;
						}
						if (validateFrameIndex > 0)
						{
							_rxBuffer.RemoveRange(0, validateFrameIndex);
						}
						byte funcCode = _rxBuffer[1];
						int expectedLength = 0;
						if ((funcCode & 0x80) != 0)
						{
							expectedLength = 5;
						}
						else if (funcCode == 0x03)
						{
							if (_rxBuffer.Count < 3) break;
							int dataByteCount = _rxBuffer[2];
							if(dataByteCount > 250)
							{
								_rxBuffer.RemoveAt(0);
								continue;
							}
							expectedLength = 3 + dataByteCount + 2;
						}
						else if (funcCode == 0x06 || funcCode == 0x10)
						{
							expectedLength = 8;
						}

						if (_rxBuffer.Count >= expectedLength)
						{
							byte[] frame = _rxBuffer.GetRange(0, expectedLength).ToArray();
							_rxBuffer.RemoveRange(0, expectedLength);
							HandleFrame?.Report(frame);
						}
						else
						{
							break;
						}
					}
					if (_rxBuffer.Count > 1024) _rxBuffer.Clear();
				}
			}
			catch (Exception ex) 
			{
				Logger.Error($"接收数据异常：{ex.Message}");
				TriggerReconnect(); // 触发看门狗
			}
		}
	}
}
