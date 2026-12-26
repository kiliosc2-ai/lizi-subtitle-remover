using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Interop;

namespace ZimuStudio {
 public sealed class SingleInstance : IDisposable {
  readonly Mutex mutex; readonly EventWaitHandle activation; RegisteredWaitHandle listener;
  public readonly bool IsPrimary;
  [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
  [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
  [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr window,int command);
  [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int processId);
  public SingleInstance(string data){
   string key;using(var hash=SHA256.Create())key=BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(Environment.UserName+"|"+Path.GetFullPath(data).ToUpperInvariant()))).Replace("-","");
   // Create the signal first so a second launch cannot miss startup registration.
   activation=new EventWaitHandle(false,EventResetMode.AutoReset,"Local\\ZimuStudio.Activate."+key);
   mutex=new Mutex(false,"Local\\ZimuStudio.Instance."+key);try{IsPrimary=mutex.WaitOne(0);}catch(AbandonedMutexException){IsPrimary=true;}
  }
  public void ActivateExisting(){
   using(var current=Process.GetCurrentProcess())foreach(var process in Process.GetProcessesByName(current.ProcessName))using(process){try{if(process.Id!=current.Id&&process.MainWindowHandle!=IntPtr.Zero)AllowSetForegroundWindow(process.Id);}catch{}}
   activation.Set();
  }
  public void Bind(Window window){
   window.Loaded+=(s,e)=>{
    listener=ThreadPool.RegisterWaitForSingleObject(activation,(state,timedOut)=>{
     if(window.Dispatcher.HasShutdownStarted)return;
     window.Dispatcher.BeginInvoke(new Action(()=>{if(!window.IsLoaded)return;IntPtr handle=new WindowInteropHelper(window).Handle;if(IsIconic(handle))ShowWindow(handle,9);window.Activate();SetForegroundWindow(handle);}),System.Windows.Threading.DispatcherPriority.Normal);
    },null,Timeout.Infinite,false);
   };
  }
  public void Dispose(){if(listener!=null)listener.Unregister(null);if(IsPrimary)mutex.ReleaseMutex();mutex.Dispose();activation.Dispose();}
 }
}
