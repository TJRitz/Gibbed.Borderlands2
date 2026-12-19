// TJ MVVM (2026-12-17): Terry's own replacement for
// Caliburn.Micro, Caliburn.Micro.Contrib, and MEF composition.
// Property notification, action messages with guards, coroutine
// results, view location/binding conventions, and explicit
// singleton composition — everything the editor actually used,
// owned here with no framework dependency.

using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;

namespace TJ.Borderlands.SaveEdit
{
    public abstract class TjPropertyChangedBase : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged = delegate { };

        public virtual void NotifyOfPropertyChange(string propertyName)
        {
            this.PropertyChanged(this, new PropertyChangedEventArgs(propertyName));
        }

        public virtual void Refresh()
        {
            this.NotifyOfPropertyChange(string.Empty);
        }

        protected bool SetProperty<T>(ref T field, T value, string propertyName)
        {
            if (EqualityComparer<T>.Default.Equals(field, value)) return false;
            field = value;
            this.NotifyOfPropertyChange(propertyName);
            return true;
        }
    }

    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false)]
    public sealed class TjExportAttribute : Attribute
    {
        public TjExportAttribute(Type contract) { this.Contract = contract; }
        public Type Contract { get; private set; }
    }

    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
    public sealed class TjImportAttribute : Attribute
    {
        public TjImportAttribute(Type contract) { this.Contract = contract; }
        public Type Contract { get; private set; }
    }

    // Explicit composition: every [TjExport] type is constructed
    // once (parameterless), then every [TjImport] property is wired
    // to the matching singleton. Deterministic, no catalog scans,
    // and a missing export fails loudly at startup naming the type.
    public sealed class TjContainer
    {
        private readonly Dictionary<Type, object> _Instances =
            new Dictionary<Type, object>();

        public TjContainer()
        {
            var exports = Assembly.GetExecutingAssembly().GetTypes()
                .Where(t => t.IsClass && t.IsAbstract == false &&
                    t.GetCustomAttributes(typeof(TjExportAttribute), false).Length > 0)
                .ToList();
            foreach (var type in exports)
            {
                var attr = (TjExportAttribute)type
                    .GetCustomAttributes(typeof(TjExportAttribute), false)[0];
                ErrorLog.LogAction("STARTUP export " + type.Name);
                this._Instances[attr.Contract] = Activator.CreateInstance(type);
            }
            foreach (var instance in this._Instances.Values.ToList())
            {
                ErrorLog.LogAction("STARTUP wire " + instance.GetType().Name);
                this.Wire(instance);
            }
        }

        public void Register<T>(T instance)
        {
            this._Instances[typeof(T)] = instance;
        }

        public T Get<T>()
        {
            object value;
            if (this._Instances.TryGetValue(typeof(T), out value)) return (T)value;
            throw new InvalidOperationException(
                "No TJ export registered for " + typeof(T).FullName + ".");
        }

        public void Wire(object instance)
        {
            foreach (var property in instance.GetType()
                .GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                var attrs = property.GetCustomAttributes(
                    typeof(TjImportAttribute), false);
                if (attrs.Length == 0 || property.CanWrite == false) continue;
                var contract = ((TjImportAttribute)attrs[0]).Contract;
                object value;
                if (this._Instances.TryGetValue(contract, out value) == false)
                {
                    throw new InvalidOperationException(
                        "No TJ export registered for " + contract.FullName +
                        " (imported by " + instance.GetType().Name + "." +
                        property.Name + ").");
                }
                property.SetValue(instance, value, null);
            }
        }
    }

    public class TjActionExecutionContext
    {
        public object Target { get; set; }
        public object Source { get; set; }
        public EventArgs EventArgs { get; set; }
    }

    public class TjResultCompletionEventArgs : EventArgs
    {
        public bool WasCancelled { get; set; }
        public Exception Error { get; set; }
    }

    public interface TjResult
    {
        void Execute(TjActionExecutionContext context);
        event EventHandler<TjResultCompletionEventArgs> Completed;
    }

    public sealed class TjDelegateResult : TjResult
    {
        private readonly Action _Action;
        public TjDelegateResult(Action action) { this._Action = action; }
        public event EventHandler<TjResultCompletionEventArgs> Completed =
            delegate { };
        public void Execute(TjActionExecutionContext context)
        {
            try
            {
                if (this._Action != null) this._Action();
                this.Completed(this, new TjResultCompletionEventArgs());
            }
            catch (Exception ex)
            {
                this.Completed(this,
                    new TjResultCompletionEventArgs { Error = ex });
            }
        }
    }

    public static class TjResultExtensions
    {
        public static IEnumerable<TjResult> AsCoroutine(this TjResult result)
        {
            yield return result;
        }

        public static TjRescueBuilder<TException> Rescue<TException>(
            this TjResult result) where TException : Exception
        {
            return new TjRescueBuilder<TException>(result);
        }

        public static TjRescueBuilder<Exception> Rescue(this TjResult result)
        {
            return new TjRescueBuilder<Exception>(result);
        }

        public static void Apply<T>(
            this IEnumerable<T> source, Action<T> action)
        {
            foreach (var item in source) action(item);
        }
    }

    public sealed class TjRescueBuilder<TException>
        where TException : Exception
    {
        private readonly TjResult _Inner;
        internal TjRescueBuilder(TjResult inner) { this._Inner = inner; }

        public TjResult Execute(
            Func<TException, IEnumerable<TjResult>> rescue)
        {
            return new TjRescueResult(this._Inner,
                ex => ex is TException
                    ? rescue((TException)ex)
                    : null);
        }
    }

    internal sealed class TjRescueResult : TjResult
    {
        private readonly TjResult _Inner;
        private readonly Func<Exception, IEnumerable<TjResult>> _Rescue;
        public TjRescueResult(
            TjResult inner,
            Func<Exception, IEnumerable<TjResult>> rescue)
        {
            this._Inner = inner;
            this._Rescue = rescue;
        }

        public event EventHandler<TjResultCompletionEventArgs> Completed =
            delegate { };

        public void Execute(TjActionExecutionContext context)
        {
            EventHandler<TjResultCompletionEventArgs> handler = null;
            handler = (sender, args) =>
            {
                this._Inner.Completed -= handler;
                if (args.Error == null)
                {
                    this.Completed(this, args);
                    return;
                }
                var rescue = this._Rescue(args.Error);
                if (rescue == null)
                {
                    this.Completed(this, args);
                    return;
                }
                TjCoroutine.BeginExecute(rescue.GetEnumerator(), context,
                    rescueArgs => this.Completed(this, rescueArgs));
            };
            this._Inner.Completed += handler;
            this._Inner.Execute(context);
        }
    }

    public static class TjCoroutine
    {
        public static void BeginExecute(
            IEnumerator<TjResult> enumerator,
            TjActionExecutionContext context,
            Action<TjResultCompletionEventArgs> callback)
        {
            if (enumerator == null) return;
            try
            {
                if (enumerator.MoveNext() == false)
                {
                    if (callback != null) callback(new TjResultCompletionEventArgs());
                    return;
                }
            }
            catch (Exception ex)
            {
                ErrorLog.Log("TJ coroutine step failed.", ex);
                if (callback != null)
                    callback(new TjResultCompletionEventArgs { Error = ex });
                return;
            }
            var current = enumerator.Current;
            if (current == null)
            {
                BeginExecute(enumerator, context, callback);
                return;
            }
            EventHandler<TjResultCompletionEventArgs> handler = null;
            handler = (sender, args) =>
            {
                current.Completed -= handler;
                if (args.WasCancelled || args.Error != null)
                {
                    if (callback != null) callback(args);
                    return;
                }
                BeginExecute(enumerator, context, callback);
            };
            current.Completed += handler;
            try
            {
                current.Execute(context);
            }
            catch (Exception ex)
            {
                current.Completed -= handler;
                ErrorLog.Log("TJ coroutine result failed.", ex);
                if (callback != null)
                    callback(new TjResultCompletionEventArgs { Error = ex });
            }
        }
    }

    public static class TjViewLocator
    {
        public static object LocateForModel(object model)
        {
            if (model == null) return null;
            var modelType = model.GetType();
            var viewName = modelType.FullName.Replace("ViewModel", "View");
            var viewType = modelType.Assembly.GetType(viewName);
            if (viewType == null)
            {
                throw new InvalidOperationException(
                    "No TJ view found for " + modelType.FullName +
                    " (looked for " + viewName + ").");
            }
            return Activator.CreateInstance(viewType);
        }
    }

    public static class TjViewBinder
    {
        public static void Bind(object model, object view)
        {
            var element = view as FrameworkElement;
            if (element == null || model == null) return;
            element.DataContext = model;
            ApplyConventions(model, element);
        }

        // Name conventions the editor relied on: an element named
        // after a view-model property binds to it, and a button
        // named after a method invokes it (honouring Can<Method>).
        // Explicit bindings always win.
        private static void ApplyConventions(object model, FrameworkElement root)
        {
            var modelType = model.GetType();
            foreach (var element in Descendants(root))
            {
                var name = element.Name;
                if (string.IsNullOrEmpty(name)) continue;
                var property = modelType.GetProperty(name);
                if (property != null && property.CanRead)
                {
                    BindProperty(element, name, property.PropertyType);
                    continue;
                }
                var button = element as ButtonBase;
                if (button != null)
                {
                    var method = modelType.GetMethod(name,
                        BindingFlags.Public | BindingFlags.Instance,
                        null, Type.EmptyTypes, null);
                    if (method != null)
                    {
                        TjMessage.AttachAction(button, name);
                    }
                }
            }
        }

        private static void BindProperty(
            FrameworkElement element, string name, Type propertyType)
        {
            DependencyProperty target = null;
            var mode = BindingMode.OneWay;
            if (element is ItemsControl &&
                typeof(IEnumerable).IsAssignableFrom(propertyType) &&
                propertyType != typeof(string))
            {
                target = ItemsControl.ItemsSourceProperty;
            }
            else if (element is TextBlock)
            {
                target = TextBlock.TextProperty;
            }
            else if (element is TextBox)
            {
                target = TextBox.TextProperty;
                mode = BindingMode.TwoWay;
            }
            else if (element is ToggleButton)
            {
                target = ToggleButton.IsCheckedProperty;
                mode = BindingMode.TwoWay;
            }
            else if (element is ContentControl)
            {
                target = ContentControl.ContentProperty;
            }
            if (target == null) return;
            if (BindingOperations.GetBinding(element, target) != null) return;
            BindingOperations.SetBinding(element, target,
                new Binding(name) { Mode = mode });
        }

        private static IEnumerable<FrameworkElement> Descendants(
            DependencyObject root)
        {
            var count = System.Windows.Media.VisualTreeHelper
                .GetChildrenCount(root);
            for (var i = 0; i < count; i++)
            {
                var child = System.Windows.Media.VisualTreeHelper
                    .GetChild(root, i);
                var element = child as FrameworkElement;
                if (element != null) yield return element;
                foreach (var nested in Descendants(child)) yield return nested;
            }
        }
    }

    // Action messages: local:TjMessage.Attach="[Event Click] =
    // [Action Save]" or the shorthand "Save" / "Save($dataContext)".
    // Multiple messages separate with ';'. A Can<Method> bool
    // property guards the element's IsEnabled, refreshed whenever
    // the view model raises PropertyChanged.
    public static class TjMessage
    {
        public static readonly DependencyProperty AttachProperty =
            DependencyProperty.RegisterAttached(
                "Attach", typeof(string), typeof(TjMessage),
                new PropertyMetadata(null, OnAttachChanged));

        public static readonly DependencyProperty TargetProperty =
            DependencyProperty.RegisterAttached(
                "Target", typeof(object), typeof(TjMessage),
                new PropertyMetadata(null));

        public static object GetTarget(DependencyObject obj)
        {
            return obj.GetValue(TargetProperty);
        }

        public static void SetTarget(DependencyObject obj, object value)
        {
            obj.SetValue(TargetProperty, value);
        }

        public static string GetAttach(DependencyObject obj)
        {
            return (string)obj.GetValue(AttachProperty);
        }

        public static void SetAttach(DependencyObject obj, string value)
        {
            obj.SetValue(AttachProperty, value);
        }

        private sealed class ActionSpec
        {
            public string EventName;
            public string MethodName;
            public string[] Arguments;
        }

        private static void OnAttachChanged(
            DependencyObject obj, DependencyPropertyChangedEventArgs e)
        {
            var element = obj as FrameworkElement;
            var text = e.NewValue as string;
            if (element == null || string.IsNullOrWhiteSpace(text)) return;
            foreach (var spec in Parse(text))
            {
                Wire(element, spec);
            }
        }

        internal static void AttachAction(FrameworkElement element, string method)
        {
            Wire(element, new ActionSpec
            {
                EventName = "Click",
                MethodName = method,
                Arguments = new string[0],
            });
        }

        private static IEnumerable<ActionSpec> Parse(string text)
        {
            foreach (var part in text.Split(';'))
            {
                var trimmed = part.Trim();
                if (trimmed.Length == 0) continue;
                var eventName = "Click";
                var action = trimmed;
                if (trimmed.StartsWith("[Shortcut "))
                {
                    var close = trimmed.IndexOf(']');
                    eventName = "Shortcut " +
                        trimmed.Substring(10, close - 10).Trim();
                    action = trimmed.Substring(close + 1).Trim();
                    if (action.StartsWith("=")) action = action.Substring(1).Trim();
                    if (action.StartsWith("[Action "))
                    {
                        action = action.Substring(8).Trim();
                        if (action.EndsWith("]"))
                            action = action.Substring(0, action.Length - 1).Trim();
                    }
                }
                else if (trimmed.StartsWith("[Event "))
                {
                    var close = trimmed.IndexOf(']');
                    eventName = trimmed.Substring(7, close - 7).Trim();
                    action = trimmed.Substring(close + 1).Trim();
                    if (action.StartsWith("=")) action = action.Substring(1).Trim();
                    if (action.StartsWith("[Action "))
                    {
                        action = action.Substring(8).Trim();
                        if (action.EndsWith("]"))
                            action = action.Substring(0, action.Length - 1).Trim();
                    }
                }
                var method = action;
                var args = new string[0];
                var paren = action.IndexOf('(');
                if (paren >= 0)
                {
                    method = action.Substring(0, paren).Trim();
                    var inner = action.Substring(paren + 1);
                    if (inner.EndsWith(")"))
                        inner = inner.Substring(0, inner.Length - 1);
                    args = inner.Split(',')
                        .Select(a => a.Trim())
                        .Where(a => a.Length > 0)
                        .ToArray();
                }
                yield return new ActionSpec
                {
                    EventName = eventName,
                    MethodName = method,
                    Arguments = args,
                };
            }
        }

        private static void Wire(FrameworkElement element, ActionSpec spec)
        {
            if (spec.EventName.StartsWith("Shortcut "))
            {
                var keys = spec.EventName.Substring(9).Split('+');
                var modifiers = ModifierKeys.None;
                for (var i = 0; i < keys.Length - 1; i++)
                {
                    modifiers |= (ModifierKeys)Enum.Parse(
                        typeof(ModifierKeys), keys[i].Trim());
                }
                var key = (Key)Enum.Parse(typeof(Key), keys[keys.Length - 1].Trim());
                var binding = new KeyBinding(
                    new TjDelegateCommand<object>(
                        _ => Invoke(element, spec, EventArgs.Empty)),
                    key, modifiers);
                RoutedEventHandler loaded = null;
                RoutedEventHandler unloaded = null;
                loaded = (sender, args) =>
                {
                    var window = Window.GetWindow(element);
                    if (window != null &&
                        window.InputBindings.Contains(binding) == false)
                    {
                        window.InputBindings.Add(binding);
                    }
                };
                unloaded = (sender, args) =>
                {
                    var window = Window.GetWindow(element);
                    if (window != null) window.InputBindings.Remove(binding);
                };
                element.Loaded += loaded;
                element.Unloaded += unloaded;
                ApplyGuard(element, spec);
                return;
            }
            var routed = FindRoutedEvent(element.GetType(), spec.EventName);
            if (routed != null)
            {
                element.AddHandler(routed,
                    new RoutedEventHandler((sender, args) =>
                        Invoke(element, spec, args)));
            }
            else
            {
                var eventInfo = element.GetType().GetEvent(spec.EventName);
                if (eventInfo == null)
                {
                    ErrorLog.Log("TJ action: no event " + spec.EventName +
                        " on " + element.GetType().Name + ".", null);
                    return;
                }
                var handlerType = eventInfo.EventHandlerType;
                Delegate handler;
                try
                {
                    handler = Delegate.CreateDelegate(handlerType,
                        new Action<object, EventArgs>((sender, args) =>
                            Invoke(element, spec, args)), "Invoke");
                }
                catch
                {
                    handler = new MouseButtonEventHandler((sender, args) =>
                        Invoke(element, spec, args));
                    if (handlerType.IsInstanceOfType(handler) == false)
                    {
                        handler = new MouseEventHandler((sender, args) =>
                            Invoke(element, spec, args));
                    }
                }
                eventInfo.AddEventHandler(element, handler);
            }
            ApplyGuard(element, spec);
            element.DataContextChanged += (sender, args) =>
                ApplyGuard(element, spec);
        }

        private static RoutedEvent FindRoutedEvent(Type type, string name)
        {
            var field = type.GetField(name + "Event",
                BindingFlags.Public | BindingFlags.Static |
                BindingFlags.FlattenHierarchy);
            if (field != null) return field.GetValue(null) as RoutedEvent;
            foreach (var candidate in EventManager.GetRoutedEvents())
            {
                if (candidate.Name == name &&
                    candidate.OwnerType.IsAssignableFrom(type))
                {
                    return candidate;
                }
            }
            return null;
        }

        private static void ApplyGuard(FrameworkElement element, ActionSpec spec)
        {
            var model = GetTarget(element) ?? element.DataContext;
            if (model == null) return;
            var guard = model.GetType().GetProperty("Can" + spec.MethodName);
            if (guard == null || guard.PropertyType != typeof(bool)) return;
            if (BindingOperations.GetBinding(element,
                    UIElement.IsEnabledProperty) != null &&
                element.ReadLocalValue(UIElement.IsEnabledProperty) !=
                    DependencyProperty.UnsetValue &&
                BindingOperations.GetBindingExpression(element,
                    UIElement.IsEnabledProperty) != null)
            {
                // An explicit IsEnabled binding already governs.
                var existing = BindingOperations.GetBinding(element,
                    UIElement.IsEnabledProperty);
                if (existing != null &&
                    existing.Path != null &&
                    existing.Path.Path != "Can" + spec.MethodName)
                {
                    return;
                }
            }
            BindingOperations.SetBinding(element,
                UIElement.IsEnabledProperty,
                new Binding("Can" + spec.MethodName) { Mode = BindingMode.OneWay });
        }

        private static void Invoke(
            FrameworkElement element, ActionSpec spec, EventArgs eventArgs)
        {
            var model = GetTarget(element) ?? element.DataContext;
            if (model == null) return;
            var methods = model.GetType().GetMethods(
                    BindingFlags.Public | BindingFlags.Instance)
                .Where(m => m.Name == spec.MethodName)
                .ToList();
            MethodInfo method = null;
            object[] values = null;
            foreach (var candidate in methods)
            {
                var parameters = candidate.GetParameters();
                if (parameters.Length != spec.Arguments.Length) continue;
                values = new object[parameters.Length];
                var ok = true;
                for (var i = 0; i < parameters.Length; i++)
                {
                    values[i] = ResolveArgument(
                        spec.Arguments[i], element, eventArgs,
                        parameters[i].ParameterType, ref ok);
                    if (ok == false) break;
                }
                if (ok) { method = candidate; break; }
            }
            if (method == null)
            {
                ErrorLog.Log("TJ action: no method " + spec.MethodName +
                    " on " + model.GetType().Name + ".", null);
                return;
            }
            try
            {
                var result = method.Invoke(model, values);
                var coroutine = result as IEnumerable<TjResult>;
                if (coroutine != null)
                {
                    TjCoroutine.BeginExecute(coroutine.GetEnumerator(),
                        new TjActionExecutionContext
                        {
                            Target = model,
                            Source = element,
                            EventArgs = eventArgs,
                        }, null);
                }
            }
            catch (TargetInvocationException ex)
            {
                ErrorLog.Log("TJ action " + spec.MethodName + " failed.",
                    ex.InnerException ?? ex);
                throw ex.InnerException ?? ex;
            }
        }

        private static object ResolveArgument(
            string argument, FrameworkElement element, EventArgs eventArgs,
            Type targetType, ref bool ok)
        {
            object value;
            if (argument == "$dataContext")
            {
                value = element.DataContext;
            }
            else if (argument == "$source")
            {
                value = element;
            }
            else if (argument == "$eventArgs")
            {
                value = eventArgs;
            }
            else if (argument.Contains("."))
            {
                // Named-element property, e.g. LocationList.SelectedItem
                var parts = argument.Split('.');
                var named = FindNamed(element, parts[0]);
                if (named == null) { ok = false; return null; }
                value = named;
                for (var i = 1; i < parts.Length; i++)
                {
                    var property = value.GetType().GetProperty(parts[i]);
                    if (property == null) { ok = false; return null; }
                    value = property.GetValue(value, null);
                    if (value == null) break;
                }
            }
            else
            {
                var property = element.DataContext == null
                    ? null
                    : element.DataContext.GetType().GetProperty(argument);
                value = property == null
                    ? argument
                    : property.GetValue(element.DataContext, null);
            }
            if (value == null) return null;
            if (targetType.IsInstanceOfType(value)) return value;
            try
            {
                return Convert.ChangeType(value, targetType);
            }
            catch
            {
                ok = false;
                return null;
            }
        }

        private static FrameworkElement FindNamed(
            FrameworkElement element, string name)
        {
            DependencyObject current = element;
            while (current != null)
            {
                var scope = NameScope.GetNameScope(current);
                if (scope != null)
                {
                    var found = scope.FindName(name) as FrameworkElement;
                    if (found != null) return found;
                }
                current = System.Windows.Media.VisualTreeHelper
                    .GetParent(current) ??
                    LogicalTreeHelper.GetParent(current);
            }
            return null;
        }
    }
}
