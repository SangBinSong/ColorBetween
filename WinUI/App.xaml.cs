using System;
using System.IO;
using System.Threading;
using Microsoft.UI.Xaml;

namespace ColorBetween;

public partial class App : Application {
    MainWindow window;
    Mutex singleton;
    public static readonly bool Test=Array.IndexOf(Environment.GetCommandLineArgs(),"--verify")>=0;
    public static string Output(string file)=>Path.Combine(AppContext.BaseDirectory,file);
    public App(){
        InitializeComponent();
        UnhandledException+=(_,e)=>{if(Test)File.WriteAllText(Output("test-error.log"),e.Exception.ToString());};
    }
    protected override void OnLaunched(LaunchActivatedEventArgs args){
        try {
            if(!Test){
                singleton=new Mutex(true,@"Local\ColorBetweenWinUI",out bool first);
                if(!first){System.Windows.Forms.MessageBox.Show("이미 실행 중입니다. 트레이의 색 사이 아이콘을 두 번 클릭하세요.","색 사이");Exit();return;}
            }
            window=new MainWindow();window.Activate();
        } catch(Exception e) {
            if(Test)File.WriteAllText(Output("test-error.log"),e.ToString());
            else System.Windows.Forms.MessageBox.Show(e.Message,"색 사이 시작 오류");
            Exit();
        }
    }
}
