using System.Windows.Input;

namespace PdfPro9000.Services
{
    /// <summary>
    /// A command backed by delegates. The owner calls <see cref="Refresh"/> when what decides
    /// <see cref="CanExecute"/> may have changed.
    /// </summary>
    public sealed class RelayCommand : ICommand
    {
        private readonly Action _execute;
        private readonly Func<bool>? _canExecute;

        /// <summary>Creates a command.</summary>
        /// <param name="execute">What the command does.</param>
        /// <param name="canExecute">Whether the command can run now, or null when it always can.</param>
        public RelayCommand(Action execute, Func<bool>? canExecute = null)
        {
            _execute = execute;
            _canExecute = canExecute;
        }

        /// <summary>Raised by <see cref="Refresh"/>.</summary>
        public event EventHandler? CanExecuteChanged;

        /// <summary>Asks the can-execute delegate; the parameter is ignored.</summary>
        public bool CanExecute(object? parameter) => _canExecute?.Invoke() ?? true;

        /// <summary>Runs the command if it can run now; the parameter is ignored.</summary>
        public void Execute(object? parameter)
        {
            if (CanExecute(parameter))
            {
                _execute();
            }
        }

        /// <summary>Asks bound menus and buttons to check again whether the command can run.</summary>
        public void Refresh() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    }
}
