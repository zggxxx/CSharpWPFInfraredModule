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
		private void Application_Startup(object sender, StartupEventArgs e)
		{
			Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
		}
	}

}
