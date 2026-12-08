using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace MentumLauncher
{
    public class AppViewModel : INotifyPropertyChanged
    {
        public InstalledApp App { get; set; } = new InstalledApp();
        
        public string Category { get; set; } = "";
        public string Description { get; set; } = "";
        public bool CanBeUninstalled { get; set; } = true;

        private bool _isSelected;
        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                if (_isSelected != value)
                {
                    _isSelected = value;
                    OnPropertyChanged();
                }
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}