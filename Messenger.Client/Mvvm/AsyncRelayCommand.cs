using System.Windows;
using System.Windows.Input;

namespace Messenger.Client.Mvvm
{
    public class AsyncRelayCommand : ICommand
    {
        private Func<Task> execute;
        private Func<bool>? canExecute;
        private bool isRunning = false;

        public AsyncRelayCommand(Func<Task> execute, Func<bool>? canExecute = null)
        {
            this.execute = execute;
            this.canExecute = canExecute;
        }

        public event EventHandler? CanExecuteChanged
        {
            add { CommandManager.RequerySuggested += value; }
            remove { CommandManager.RequerySuggested -= value; }
        }

        public bool CanExecute(object? parameter)
        {
            return isRunning == false && (canExecute == null || canExecute());
        }

        public async void Execute(object? parameter)
        {
            isRunning = true;
            CommandManager.InvalidateRequerySuggested();

            try
            {
                await execute();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Неожиданная ошибка: " + ex.Message);
            }
            finally
            {
                isRunning = false;
                CommandManager.InvalidateRequerySuggested();
            }
        }
    }
}
