using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Step4_SerialPort.Common;
using Step4_SerialPort.Common.Utils;
using Step4_SerialPort.Service;
using Step4_SerialPort.Service.Impl;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.IO;
using System.IO.Ports;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Xml.Linq;

namespace Step4_SerialPort.ViewModel
{
	public partial class  MainViewModel: ObservableValidator
	{
		private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();
		private readonly ICommunicationService _communicationService;
		private readonly ConfigService _configService;
		private readonly AppConfig _appConfig;

		private string _currentCommandType = string.Empty;
		public ObservableCollection<string> SerialPorts { get; } = new ObservableCollection<string>(SerialPort.GetPortNames());
		public ObservableCollection<BaudRates> BaudRates { get; } = new (Enum.GetValues<BaudRatesEnum>().Select(x=>new Common.BaudRates(x)));
		public ObservableCollection<int> StudyGroups { get; } = new ObservableCollection<int> (Enumerable.Range(1,84));
		public ObservableCollection<int> ComboStudyGroups { get; } = new();
		public ObservableCollection<int> Addrs { get; } = new ObservableCollection<int>(Enumerable.Range(1,247));

		[ObservableProperty]
		[NotifyCanExecuteChangedFor(nameof(StartCommand))]
		public BaudRatesEnum _selectedBaudRates = BaudRatesEnum.BR_115200;
		partial void OnSelectedBaudRatesChanged(BaudRatesEnum oldValue, BaudRatesEnum newValue)
		{
			((ModbusRTUTransportConfig)_appConfig.TransportConfig).BaudRates = newValue;
		}

		[ObservableProperty]
		public int _selectedBaudRatesIndex = 0;

		[ObservableProperty]
		[NotifyCanExecuteChangedFor(nameof(StartCommand))]
		public string _selectedSerialPort;
		partial void OnSelectedSerialPortChanged(string? oldValue, string newValue)
		{
			if(_appConfig.TransportConfig is ModbusRTUTransportConfig rtuConfig)
			{
				rtuConfig.PortName = newValue;
			}
		}

		[ObservableProperty]
		public int _selectedStudyGroup = 1;

		[ObservableProperty]
		public int _selectedCbStudyGroup = 1;

		[ObservableProperty]
		public int _addedCbStudyGroup = -1;

		[ObservableProperty]
		public int _selectedAddr = 1;
		private int _preAddr = 1;

		[Required]
		[Range(0,2550)]
		[NotifyDataErrorInfo]
		[ObservableProperty]
		private int? _interval = 100;

		[ObservableProperty]
		[NotifyCanExecuteChangedFor(nameof(SendUserInputCommand))]
		public string _inputText;

		[ObservableProperty]
		public string _receivedText;

		private readonly StringBuilder _outPutTxt = new StringBuilder();

		[ObservableProperty]
		public string _msg;

		[ObservableProperty]
		public string _resultMsg;

		[ObservableProperty]
		[NotifyCanExecuteChangedFor(nameof(SendUserInputCommand)),NotifyCanExecuteChangedFor(nameof(StartCommand)),
		NotifyCanExecuteChangedFor(nameof(StopCommand)),NotifyCanExecuteChangedFor(nameof(TestPortCommand)),
		NotifyCanExecuteChangedFor(nameof(QueryBaudRatesCommand)), NotifyCanExecuteChangedFor(nameof(SetBaudRatesCommand)),
		NotifyCanExecuteChangedFor(nameof(QueryAddrCommand)),NotifyCanExecuteChangedFor(nameof(SetAddrCommand)),
		NotifyCanExecuteChangedFor(nameof(QueryStudyStatusCommand)), NotifyCanExecuteChangedFor(nameof(StudyCommand)),
		NotifyCanExecuteChangedFor(nameof(SendRayCommand)), NotifyCanExecuteChangedFor(nameof(QueryVersionCommand)),
		NotifyCanExecuteChangedFor(nameof(ExitStudyCommand)),NotifyCanExecuteChangedFor(nameof(ResetCommand)),
		NotifyCanExecuteChangedFor(nameof(DeviceFormatCommand)),NotifyCanExecuteChangedFor(nameof(QueryComboIntervalCommand)),
		NotifyCanExecuteChangedFor(nameof(SetComboIntervalCommand)),NotifyCanExecuteChangedFor(nameof(SendComboRayCommand))]
		public bool _isRunning = false;

		[ObservableProperty]
		[NotifyCanExecuteChangedFor(nameof(SendUserInputCommand)), NotifyCanExecuteChangedFor(nameof(StartCommand)),
		NotifyCanExecuteChangedFor(nameof(StopCommand)), NotifyCanExecuteChangedFor(nameof(TestPortCommand)),
		NotifyCanExecuteChangedFor(nameof(QueryBaudRatesCommand)), NotifyCanExecuteChangedFor(nameof(SetBaudRatesCommand)),
		NotifyCanExecuteChangedFor(nameof(QueryAddrCommand)), NotifyCanExecuteChangedFor(nameof(SetAddrCommand)),
		NotifyCanExecuteChangedFor(nameof(QueryStudyStatusCommand)), NotifyCanExecuteChangedFor(nameof(StudyCommand)),
		NotifyCanExecuteChangedFor(nameof(SendRayCommand)), NotifyCanExecuteChangedFor(nameof(QueryVersionCommand)),
		NotifyCanExecuteChangedFor(nameof(ExitStudyCommand)), NotifyCanExecuteChangedFor(nameof(ResetCommand)),
		NotifyCanExecuteChangedFor(nameof(DeviceFormatCommand)), NotifyCanExecuteChangedFor(nameof(QueryComboIntervalCommand)),
		NotifyCanExecuteChangedFor(nameof(SetComboIntervalCommand)),NotifyCanExecuteChangedFor(nameof(SendComboRayCommand))]
		private bool _isWaitingForReply = false;

		[RelayCommand(CanExecute = nameof(CanStart))]
		public void Start()
		{
			try
			{
				_appConfig.TransportConfig = new ModbusRTUTransportConfig()
				{
					PortName = SelectedSerialPort,
					BaudRates = SelectedBaudRates
				};
				_communicationService.Connect(_appConfig.TransportConfig);
				_configService.Save(_appConfig);
			}
			catch (Exception ex)
			{
				Msg = $"串口打开失败：{ex.Message}";
			}
		}
		private bool CanStart()=>!IsRunning && SelectedBaudRates != 0 && !string.IsNullOrEmpty(SelectedSerialPort);


		[RelayCommand(CanExecute = nameof(CanStop))]
		public void Stop()
		{
			try
			{
				_communicationService.Disconnect();
			}
			catch (Exception ex)
			{
				Logger.Error($"关闭串口时发生异常：{ex.Message}");
				Msg = "关闭异常，请检查硬件";
			}
			finally
			{
				IsRunning = false;
				IsWaitingForReply = false;
				ReceivedText = string.Empty;
				ResultMsg = string.Empty;
				_outPutTxt.Clear();
			}

		}

		private bool CanStop() => IsRunning;

		[RelayCommand(CanExecute = nameof(CanSend))]
		public void SendUserInput() {
			try
			{
				byte[] source = InputText.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(x => Convert.ToByte(x, 16)).ToArray();
				if (source.Length < 6)
				{
					Msg = "指令长度不足";
					return;
				}
				byte[] frame = new byte[source.Length + 2];
				Array.Copy(source, frame, source.Length);
				int crc = CRC16.CRC(source);
				frame[source.Length] = (byte)(crc & 0xff);
				frame[source.Length + 1] = (byte)((crc >> 8) & 0xff);
				_communicationService.SendRawBytes(frame);
			}
			catch (Exception)
			{
				Msg = "发送失败：请输入正确的 16 进制格式（例如：01 03 00 00 00 01）";
			}
			
		}
		private bool CanSend() { return IsRunning && !string.IsNullOrEmpty(InputText); }
		[RelayCommand(CanExecute = nameof(CanSendCommand))]
		public void TestPort()
		{
			_currentCommandType = "TestPort";
			SendCommand();
		}
		[RelayCommand(CanExecute = nameof(CanSendCommand))]
		public void QueryBaudRates()
		{
			_currentCommandType = "BaudRates";
			SendCommand();
		}
		[RelayCommand(CanExecute = nameof(CanSendCommand))]
		public void QueryVersion()
		{
			_currentCommandType = "Version";
			SendCommand();
		}
		[RelayCommand(CanExecute = nameof(CanSendCommand))]
		public void QueryAddr()
		{
			_currentCommandType = "Addr";
			SendCommand();
		}
		[RelayCommand(CanExecute = nameof(CanSendCommand))]
		public void QueryStudyStatus()
		{
			_currentCommandType = "StudyStatus";
			SendCommand();
		}
		[RelayCommand(CanExecute = nameof(CanSendCommand))]
		public void QueryComboInterval()
		{
			_currentCommandType = "QueryComboInterval";
			SendCommand();
		}
		[RelayCommand(CanExecute = nameof(CanSendCommand))]
		public void SetAddr()
		{
			_currentCommandType = "SetAddr";
			SendCommand((ushort)SelectedAddr);
		}
		[RelayCommand(CanExecute = nameof(CanSendCommand))]
		public void SetBaudRates()
		{
			_currentCommandType = "SetBaudRates";
			SendCommand((ushort)SelectedBaudRatesIndex);
		}
		[RelayCommand(CanExecute = nameof(CanSendCommand))]
		public void Study()
		{
			_currentCommandType = "Study";
			SendCommand((ushort)(SelectedStudyGroup - 1));
		}
		[RelayCommand(CanExecute = nameof(CanSendCommand))]
		public void SendRay()
		{
			_currentCommandType = "SendRay";
			SendCommand((ushort)(SelectedStudyGroup - 1));
		}
		[RelayCommand(CanExecute = nameof(CanSendCommand))]
		public void ExitStudy()
		{
			_currentCommandType = "ExitStudy";
			SendCommand();
		}
		[RelayCommand(CanExecute = nameof(CanSendCommand))]
		public void Reset()
		{
			_currentCommandType = "Reset";
			SendCommand();
		}
		[RelayCommand(CanExecute = nameof(CanSendCommand))]
		public void DeviceFormat()
		{
			_currentCommandType = "Format";
			SendCommand();
		}
		[RelayCommand(CanExecute = nameof(CanSetInterval))]
		public void SetComboInterval()
		{
			_currentCommandType = "SetComboInterval";
			SendCommand((ushort)(Interval/10));
		}
		[RelayCommand(CanExecute = nameof(CanSendCombo))]
		public void SendComboRay()
		{
			_currentCommandType = "SendComboRay";
			SendCommand(ComboStudyGroups.Select(x=>(ushort)(x-1)).ToArray());
		}
		[RelayCommand]
		public void AddComboStudyGroup()
		{
			if (ComboStudyGroups.IndexOf(SelectedCbStudyGroup) < 0 && ComboStudyGroups.Count < 8)
			{
				ComboStudyGroups.Add(SelectedCbStudyGroup);
			}
		}
		[RelayCommand]
		public void RemoveComboStudyGroup()
		{
			ComboStudyGroups.Remove(AddedCbStudyGroup);
		}

		private bool CanSendCommand() => IsRunning && IsWaitingForReply == false;
		private bool CanSetInterval() {
			return IsRunning && !HasErrors && IsWaitingForReply == false;
		}
		private bool CanSendCombo()=>IsRunning && ComboStudyGroups.Count > 0 && IsWaitingForReply == false;
		private async void SendCommand(object data = null)
		{
			if (IsWaitingForReply)
			{
				Logger.Warn("上一指令尚未响应，拦截发送！");
				return; // 兜底拦截
			}
			try
			{
				IsWaitingForReply = true;
				byte slaveId = (byte)_preAddr;
				await _communicationService.SendCommand(_currentCommandType,slaveId, data);
			}
			catch (Exception ex)
			{
				Msg = ex.Message;
				Logger.Error(Msg);
			}
			finally
			{
				IsWaitingForReply = false;
			}
		}

		[RelayCommand]
		public void Clear()
		{
			_outPutTxt.Clear();
			ReceivedText = _outPutTxt.ToString();

		}
		public MainViewModel(CommunicationServiceFactory factory,ConfigService configService)
		{
			_configService = configService;
			_appConfig = _configService.Load();
			_communicationService = factory.Create(_appConfig);
			var config = (ModbusRTUTransportConfig)_appConfig.TransportConfig;
			if (SerialPorts.Count > 0)
			{
				try
				{
					SelectedSerialPort = SerialPorts.First(x=>x.Equals(config.PortName));
				}
				catch
				{
					SelectedSerialPort = SerialPorts[0];
				}
			}
			if(BaudRates.Count > 0)
			{
				try
				{
					SelectedBaudRates = BaudRates.First(x=> x.Value == config.BaudRates).Value;
				}
				catch
				{
				}
			}
			ErrorsChanged += (s, e) =>
			{
				SetComboIntervalCommand.NotifyCanExecuteChanged();
			};
			ComboStudyGroups.CollectionChanged += ComboStudyGroups_CollectionChanged;
			_communicationService.OnConnectionStatusChanged = new Progress<bool>((isConnected)=> 
			{
				if (isConnected)
				{
					IsRunning = true;
					Msg = "串口连接成功！"; // 不管是重连还是手动，都提示这个
					Logger.Info(Msg);
				}
				else
				{
					IsRunning = false;
					IsWaitingForReply = false;
					Msg = "连接断开";
					Logger.Warn(Msg);
				}
			});
			_communicationService.OnRawDataReceived = new Progress<Result>((result) =>
			{
				IsWaitingForReply = false;
				SendDisplayText(result.RawFrame,"RX");
				if ((result.Code & 0x80)!=0)
				{
					Msg = result.Msg;
				}
				else if (result.Code >= 0x03 && result.Code <= 0x10)
				{
					ResultMsg = result.Msg;
				}
				if(result.CommandType == "SetAddr")
				{
					_preAddr = SelectedAddr;
					ResultMsg = $"{result.Msg}{_preAddr}"; 
				}
			});
			_communicationService.OnFrameSent = new Progress<byte[]>((frame) =>
			{
				SendDisplayText(frame, "TX");
				Msg = "已发送指令";
				Logger.Info($"执行命令{_currentCommandType}，指令：{string.Join(' ', frame.Select(x => x.ToString("X2")))}");
			});
		}


		private void ComboStudyGroups_CollectionChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
		{
			SendComboRayCommand.NotifyCanExecuteChanged();
		}
		private void SendDisplayText(byte[] frame, string direction)
		{
			_outPutTxt.AppendLine($"{direction}:{string.Join(' ', frame.Select(x => x.ToString("X2")))}");
			ReceivedText = _outPutTxt.ToString();
		}
	}
}
