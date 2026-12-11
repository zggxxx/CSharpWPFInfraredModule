using Microsoft.Extensions.DependencyInjection;
using NLog;
using Step4_SerialPort.Common;
using Step4_SerialPort.Service;
using Step4_SerialPort.Service.Impl;
using Step4_SerialPort.ViewModel;
using System.Configuration;
using System.Data;
using System.Text;
using System.Windows;

namespace Step4_SerialPort
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
	{
		public static IServiceProvider ServiceProvider { get; private set; }
		private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
		protected override void OnStartup(StartupEventArgs e)
		{
			base.OnStartup(e);
			this.DispatcherUnhandledException += (s, args) =>
			{
				Logger.Error($"UI线程异常：{args.Exception.Message}", args.Exception);
				MessageBox.Show($"程序发生未捕获异常，已拦截：\n{args.Exception.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
				args.Handled = true; // 阻止程序闪退
			};

			TaskScheduler.UnobservedTaskException += (s, args) =>
			{
				Logger.Error($"Task异常：{args.Exception.Message}", args.Exception);
				args.SetObserved(); // 标记已处理，防止程序崩溃
			};
			var serviceCollection = new ServiceCollection();
			serviceCollection.AddSingleton<ITransport, SerialTransport>();
			serviceCollection.AddSingleton<IModbusParser, ModbusRTUParser>();
			serviceCollection.AddSingleton<ICommunicationService, ModbusRTUService>();

			serviceCollection.AddSingleton<CommunicationServiceFactory>();

			serviceCollection.AddSingleton<ConfigService>();

			serviceCollection.AddSingleton<MainViewModel>();
			serviceCollection.AddSingleton<MainWindow>();

			ServiceProvider = serviceCollection.BuildServiceProvider();
			var mainWindow = ServiceProvider.GetRequiredService<MainWindow>();
			mainWindow.Show();
			
		}
	}

}
