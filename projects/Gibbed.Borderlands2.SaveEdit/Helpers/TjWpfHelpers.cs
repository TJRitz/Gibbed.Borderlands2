// TJ's WPF helpers, replacing the inherited Gearbox submodule
// helpers (stream 4, Dec 17 2026). Same behavior, TJ-owned code:
// retrying clipboard, enum/null converters, property proxy,
// external hyperlinks, delegate command, and Caliburn file
// dialog results whose completion runs after the dialog closes.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Navigation;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Gibbed.Borderlands2.SaveEdit
{
    public sealed class TjDelegateCommand<T> : ICommand
    {
        private readonly Predicate<T> _CanExecute;
        private readonly Action<T> _Execute;
        public event EventHandler CanExecuteChanged;
        public TjDelegateCommand(Action<T> execute) : this(execute,null) {}
        public TjDelegateCommand(Action<T> execute,Predicate<T> canExecute)
        { _Execute=execute; _CanExecute=canExecute; }
        public bool CanExecute(object parameter)
        { return _CanExecute==null || _CanExecute((T)parameter); }
        public void Execute(object parameter){ _Execute((T)parameter); }
        public void RaiseCanExecuteChanged()
        { var h=CanExecuteChanged; if(h!=null)h(this,EventArgs.Empty); }
    }

    public sealed class TjEnumToBooleanConverter : IValueConverter
    {
        public object Convert(object value,Type targetType,object parameter,CultureInfo culture)
        {
            var text=parameter as string;
            if(text==null||value==null||Enum.IsDefined(value.GetType(),value)==false)
                return DependencyProperty.UnsetValue;
            return Enum.Parse(value.GetType(),text).Equals(value);
        }
        public object ConvertBack(object value,Type targetType,object parameter,CultureInfo culture)
        {
            var text=parameter as string;
            if(text==null)return DependencyProperty.UnsetValue;
            return Enum.Parse(targetType,text);
        }
    }

    public sealed class TjNullToBooleanConverter : IValueConverter
    {
        public object Convert(object value,Type targetType,object parameter,CultureInfo culture)
        { return (value==null) ^ (parameter!=null); }
        public object ConvertBack(object value,Type targetType,object parameter,CultureInfo culture)
        { return value; }
    }

    public static class TjHyperlinkExtensions
    {
        public static bool GetIsExternal(DependencyObject obj)
        { return (bool)obj.GetValue(IsExternalProperty); }
        public static void SetIsExternal(DependencyObject obj,bool value)
        { obj.SetValue(IsExternalProperty,value); }
        public static readonly DependencyProperty IsExternalProperty=
            DependencyProperty.RegisterAttached("IsExternal",typeof(bool),
                typeof(TjHyperlinkExtensions),
                new UIPropertyMetadata(false,OnChanged));
        private static void OnChanged(object sender,DependencyPropertyChangedEventArgs args)
        {
            var link=sender as Hyperlink; if(link==null)return;
            if((bool)args.NewValue)link.RequestNavigate+=OnNavigate;
            else link.RequestNavigate-=OnNavigate;
        }
        private static void OnNavigate(object sender,RequestNavigateEventArgs e)
        {
            Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri));
            e.Handled=true;
        }
    }

    /// <summary>Binding proxy: In feeds Out, Out binds two-way,
    /// letting a one-way source drive a two-way target.</summary>
    public sealed class TjPropertyProxy : FrameworkElement
    {
        public static readonly DependencyProperty InProperty;
        public static readonly DependencyProperty OutProperty;
        public TjPropertyProxy(){ Visibility=Visibility.Collapsed; }
        static TjPropertyProxy()
        {
            var inMetadata=new FrameworkPropertyMetadata((p,args)=>{
                var proxy=p as TjPropertyProxy;
                if(proxy!=null&&BindingOperations.GetBinding(p,OutProperty)!=null)
                    proxy.Out=args.NewValue;
            }){BindsTwoWayByDefault=false,DefaultUpdateSourceTrigger=UpdateSourceTrigger.PropertyChanged};
            InProperty=DependencyProperty.Register(nameof(In),typeof(object),typeof(TjPropertyProxy),inMetadata);
            var outMetadata=new FrameworkPropertyMetadata((p,args)=>{
                var source=DependencyPropertyHelper.GetValueSource(p,args.Property);
                var proxy=p as TjPropertyProxy;
                if(proxy!=null&&source.BaseValueSource!=BaseValueSource.Local&&
                   ReferenceEquals(args.NewValue,proxy.In)==false)
                {
                    Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.DataBind,
                        new System.Action(()=>{proxy.Out=proxy.In;}));
                }
            }){BindsTwoWayByDefault=true,DefaultUpdateSourceTrigger=UpdateSourceTrigger.PropertyChanged};
            OutProperty=DependencyProperty.Register(nameof(Out),typeof(object),typeof(TjPropertyProxy),outMetadata);
        }
        public object In{get{return GetValue(InProperty);}set{SetValue(InProperty,value);}}
        public object Out{
            get{return GetValue(OutProperty);}
            set{SetValue(OutProperty,value);
                var expr=GetBindingExpression(OutProperty);
                if(expr!=null)expr.UpdateSource();}
        }
    }

    /// <summary>Clipboard access that retries through the
    /// transient COM clipboard-busy errors instead of throwing.</summary>
    public static class TjClipboard
    {
        public enum Result{Success=0,Failure}
        private static bool IsBusy(uint code)
        { return code>=0x800401D0u&&code<=0x800401D4u; }
        private static Result TryAgain(System.Action action)
        {
            for(int i=0;;i++){
                try{action();return Result.Success;}
                catch(COMException e){
                    if(IsBusy((uint)e.ErrorCode)==false)throw;
                    if(i>=5)return Result.Failure;
                    Thread.Sleep(100);
                }
            }
        }
        private static Result TryAgain<T>(Func<T> func,out T result)
        {
            for(int i=0;;i++){
                try{result=func();return Result.Success;}
                catch(COMException e){
                    if(IsBusy((uint)e.ErrorCode)==false)throw;
                    if(i>=5){result=default(T);return Result.Failure;}
                    Thread.Sleep(100);
                }
            }
        }
        public static Result Clear(){return TryAgain(Clipboard.Clear);}
        public static Result ContainsText(TextDataFormat format,out bool result)
        { return TryAgain(()=>Clipboard.ContainsText(format),out result); }
        public static Result GetText(out string result)
        { return TryAgain(Clipboard.GetText,out result); }
        public static Result SetText(string text)
        { return TryAgain(()=>Clipboard.SetText(text)); }
        public static Result SetDataObject(object data,bool copy)
        { return TryAgain(()=>Clipboard.SetDataObject(data,copy)); }
    }

    public sealed class TjFileFilterCollection
    {
        private readonly List<Builder> _Filters=new List<Builder>();
        private Builder _Default;
        public string DefaultExtension{get;private set;}
        public Builder AddFilter(string extension,bool isDefault=false)
        {
            var b=new Builder(this,new[]{extension}); _Filters.Add(b);
            if(isDefault)_Default=b;
            if(string.IsNullOrEmpty(DefaultExtension)||isDefault)DefaultExtension=extension;
            return b;
        }
        public Builder AddFilter(params string[] extensions)
        {
            var b=new Builder(this,extensions); _Filters.Add(b); return b;
        }
        public TjFileFilterCollection AddAllFilesFilter(bool isDefault=false)
        {
            AddFilter("*",isDefault).WithDescription("All Files");
            return this;
        }
        public string CreateFilterExpression()
        {
            if(_Filters.Count==0)return "All Files (*.*)|*.*";
            return string.Join("|",_Filters.Select(f=>f.Description+"|"+f.Pattern));
        }
        public int GetFilterIndex()
        {
            if(_Default==null)return 0;
            int i=_Filters.IndexOf(_Default);
            return i<0?0:i+1;
        }
        public sealed class Builder
        {
            private readonly TjFileFilterCollection _Owner;
            private readonly string[] _Extensions;
            internal string Description{get;private set;}
            internal Builder(TjFileFilterCollection owner,string[] extensions)
            {
                if(owner==null)throw new ArgumentNullException(nameof(owner));
                if(extensions==null||extensions.Length==0||extensions.All(string.IsNullOrWhiteSpace))
                    throw new ArgumentException("you must specify at least one extension",nameof(extensions));
                _Owner=owner; _Extensions=extensions;
            }
            internal string Pattern{
                get{return string.Join(";",_Extensions.Select(e=>"*."+e));}
            }
            public TjFileFilterCollection WithDescription(string description,bool appendExtensions=true)
            {
                Description=appendExtensions
                    ? string.Format(CultureInfo.InvariantCulture,"{0} ({1})",description,Pattern)
                    : description;
                return _Owner;
            }
            public TjFileFilterCollection WithDefaultDescription()
            {
                Description=string.Join(", ",_Extensions.Select(Capitalize))+"-Files";
                return _Owner;
            }
            private static string Capitalize(string s)
            {
                if(string.IsNullOrWhiteSpace(s))return s;
                return s.Length==1?s.ToUpper():s.Substring(0,1).ToUpper()+s.Substring(1);
            }
        }
    }

    public class TjOpenFileResult : TjResult
    {
        private readonly TjFileFilterCollection _Filters=new TjFileFilterCollection();
        private readonly string _Title;
        private bool _AllowMultiple;
        private bool _IgnoreCancel;
        private string _InitialDirectory;
        private Action<string[]> _FileAction;
        private Action<int> _FilterIndexAction;
        private EventHandler<TjResultCompletionEventArgs> _Completed=delegate{};
        public TjOpenFileResult(string title=null){_Title=title;}
        public string FileName{get{return FileNames!=null&&FileNames.Length>0?FileNames[0]:null;}}
        public string[] FileNames{get;private set;}
        public int FilterIndex{get;private set;}
        void TjResult.Execute(TjActionExecutionContext context)
        {
            var dialog=CreateDialog();
            if(dialog.ShowDialog()!=true){
                _Completed(this,new TjResultCompletionEventArgs{WasCancelled=_IgnoreCancel==false});
                return;
            }
            FileNames=dialog.FileNames; FilterIndex=dialog.FilterIndex;
            var args=new TjResultCompletionEventArgs();
            try{
                if(_FileAction!=null)_FileAction(FileNames);
                if(_FilterIndexAction!=null)_FilterIndexAction(FilterIndex);
            }catch(Exception e){args.Error=e;}
            _Completed(this,args);
        }
        event EventHandler<TjResultCompletionEventArgs> TjResult.Completed{
            add{_Completed+=value;} remove{_Completed-=value;}
        }
        protected virtual OpenFileDialog CreateDialog()
        {
            return new OpenFileDialog{
                Title=_Title,
                Filter=_Filters.CreateFilterExpression(),
                FilterIndex=_Filters.GetFilterIndex(),
                InitialDirectory=_InitialDirectory,
                Multiselect=_AllowMultiple,
                CheckFileExists=true,
                CheckPathExists=true,
            };
        }
        public TjOpenFileResult WithFileDo(Action<string> action)
        {_FileAction=files=>action(files[0]);return this;}
        public TjOpenFileResult WithFilesDo(Action<string[]> action)
        {_FileAction=action;return this;}
        public TjOpenFileResult WithFilterIndexDo(Action<int> action)
        {_FilterIndexAction=action;return this;}
        public TjOpenFileResult FilterFiles(Action<TjFileFilterCollection> action)
        {
            if(action==null)throw new ArgumentNullException(nameof(action));
            action(_Filters); return this;
        }
        public TjOpenFileResult In(string directory)
        {
            if(Directory.Exists(directory)==false)
                throw new ArgumentException(string.Format("Directory '{0}' doesn't exist",directory));
            _InitialDirectory=directory; return this;
        }
        public TjOpenFileResult AllowMultipleFiles(){_AllowMultiple=true;return this;}
        public TjOpenFileResult IgnoreUserCancel(){_IgnoreCancel=true;return this;}
    }

    public class TjSaveFileResult : TjResult
    {
        private readonly TjFileFilterCollection _Filters=new TjFileFilterCollection();
        private readonly string _Title;
        private bool _IgnoreCancel;
        private bool _PromptCreate;
        private bool _PromptOverwrite;
        private string _InitialDirectory;
        private Action<string> _FileAction;
        private EventHandler<TjResultCompletionEventArgs> _Completed=delegate{};
        public TjSaveFileResult(string title=null){_Title=title;}
        public string FileName{get;private set;}
        void TjResult.Execute(TjActionExecutionContext context)
        {
            var dialog=CreateDialog();
            if(dialog.ShowDialog()!=true){
                _Completed(this,new TjResultCompletionEventArgs{WasCancelled=_IgnoreCancel==false});
                return;
            }
            FileName=dialog.FileName;
            var args=new TjResultCompletionEventArgs();
            try{if(_FileAction!=null)_FileAction(FileName);}
            catch(Exception e){args.Error=e;}
            _Completed(this,args);
        }
        event EventHandler<TjResultCompletionEventArgs> TjResult.Completed{
            add{_Completed+=value;} remove{_Completed-=value;}
        }
        protected virtual SaveFileDialog CreateDialog()
        {
            return new SaveFileDialog{
                DefaultExt=_Filters.DefaultExtension,
                Title=_Title,
                Filter=_Filters.CreateFilterExpression(),
                FilterIndex=_Filters.GetFilterIndex(),
                InitialDirectory=_InitialDirectory,
                OverwritePrompt=_PromptOverwrite,
                CreatePrompt=_PromptCreate,
                AddExtension=true,
                CheckPathExists=true,
            };
        }
        public TjSaveFileResult WithFileDo(Action<string> action)
        {_FileAction=action;return this;}
        public TjSaveFileResult FilterFiles(Action<TjFileFilterCollection> action)
        {
            if(action==null)throw new ArgumentNullException(nameof(action));
            action(_Filters); return this;
        }
        public TjSaveFileResult In(string directory)
        {
            if(Directory.Exists(directory)==false)
                throw new ArgumentException(string.Format("Directory '{0}' doesn't exist",directory));
            _InitialDirectory=directory; return this;
        }
        public TjSaveFileResult PromptForOverwrite(){_PromptOverwrite=true;return this;}
        public TjSaveFileResult PromptForCreate(){_PromptCreate=true;return this;}
        public TjSaveFileResult IgnoreUserCancel(){_IgnoreCancel=true;return this;}
    }
}
