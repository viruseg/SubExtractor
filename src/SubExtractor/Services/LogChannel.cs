using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using SubExtractor.ViewModels;

namespace SubExtractor.Services;

public sealed class LogChannel : INotifyPropertyChanged
{
    private string _lastMessage = string.Empty;
    private bool _lastIsError;
    private long _sequence;

    public event PropertyChangedEventHandler? PropertyChanged;

    public event EventHandler? Changed;

    public ObservableCollection<LogEntry> Entries { get; } = [];

    public long Sequence => _sequence;

    public string LastMessage
    {
        get => _lastMessage;
        private set => Set(ref _lastMessage, value);
    }

    public bool LastIsError
    {
        get => _lastIsError;
        private set => Set(ref _lastIsError, value);
    }

    public LogEntry Add(string message, bool isError = false)
    {
        var entry = new LogEntry(DateTime.Now.ToString("HH:mm:ss"), message, isError);
        Entries.Add(entry);
        Touch(message, isError);
        return entry;
    }

    public void Update(LogEntry entry, string message, bool isError = false)
    {
        entry.Message = message;
        entry.IsError = isError;

        if (Entries.Count > 0 && ReferenceEquals(Entries[^1], entry))
        {
            Touch(message, isError);
        }
    }

    public void AddSeparator()
    {
        if (Entries.Count == 0)
        {
            return;
        }

        Entries.Add(new LogEntry(DateTime.Now.ToString("HH:mm:ss"), string.Empty, isSeparator: true));
    }

    private void Touch(string message, bool isError)
    {
        _sequence++;
        LastMessage = message;
        LastIsError = isError;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Set<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return;
        }

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
