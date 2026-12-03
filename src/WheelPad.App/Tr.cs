using Avalonia;
using Avalonia.Data;

namespace WheelPad;

/// <summary>A text that follows the language, for XAML: {w:Tr 'Save'}</summary>
public sealed class Tr(string english)
{
    public BindingBase ProvideValue() => new Follow(english).ToBinding();

    sealed class Follow(string english) : IObservable<string>
    {
        public IDisposable Subscribe(IObserver<string> to)
        {
            void Tell() => to.OnNext(Lang.Find(english));
            Lang.Changed += Tell; Tell();
            return new Ending(() => Lang.Changed -= Tell);
        }
    }

    sealed class Ending(Action a) : IDisposable { public void Dispose() => a(); }
}
