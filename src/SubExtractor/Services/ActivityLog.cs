using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace SubExtractor.Services;

public sealed class ActivityLog : INotifyPropertyChanged
{
    private string _title = "Activity log";
    private string _statusMessage = string.Empty;
    private bool _statusIsError;
    private bool _isRunning;
    private bool _isCancelRequested;
    private double? _progress;

    public event PropertyChangedEventHandler? PropertyChanged;

    public event EventHandler? CancelRequested;

    public ActivityLog()
    {
        Program.Changed += RefreshStatus;
        Operations.Changed += RefreshStatus;
    }

    public LogChannel Program { get; } = new();

    public LogChannel Operations { get; } = new();

    public LogChannel Replacements { get; } = new();

    public string Title
    {
        get => _title;
        private set => Set(ref _title, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => Set(ref _statusMessage, value);
    }

    public bool StatusIsError
    {
        get => _statusIsError;
        private set => Set(ref _statusIsError, value);
    }

    public bool IsRunning
    {
        get => _isRunning;
        private set => Set(ref _isRunning, value);
    }

    public bool IsCancelRequested
    {
        get => _isCancelRequested;
        private set => Set(ref _isCancelRequested, value);
    }

    public double? Progress
    {
        get => _progress;
        private set => Set(ref _progress, value);
    }

    public void BeginOperation(string title, LogChannel? separatorChannel = null)
    {
        (separatorChannel ?? Operations).AddSeparator();
        Title = title;
        IsCancelRequested = false;
        Progress = 0;
        IsRunning = true;
    }

    public void SetProgress(double? percent) => Progress = percent;

    public void EndOperation() => IsRunning = false;

    public void RequestCancel()
    {
        if (!IsRunning || IsCancelRequested)
        {
            return;
        }

        IsCancelRequested = true;
        CancelRequested?.Invoke(this, EventArgs.Empty);
    }

    private void RefreshStatus(object? sender, EventArgs e)
    {
        var channel = Program.Sequence >= Operations.Sequence ? Program : Operations;
        StatusMessage = channel.LastMessage;
        StatusIsError = channel.LastIsError;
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
