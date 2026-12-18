using System.Collections.ObjectModel;
using System.Windows.Input;

namespace SampleApp.Wpf.ViewModels
{
    public sealed class MainViewModel : ViewModelBase
    {
        public string Title => "People";

        public ObservableCollection<PersonViewModel> People { get; } = [];

        public int PersonCount => People.Count;

        public ICommand SaveCommand { get; } = new SaveCommand();

        public string SearchTerm
        {
            get;

            set
            {
                field = value;
                OnPropertyChanged();
            }
        } = string.Empty;

        public PersonViewModel? SelectedPerson
        {
            get;

            set
            {
                field = value;
                OnPropertyChanged();
            }
        }

        public bool IsBusy
        {
            get;

            set
            {
                field = value;
                OnPropertyChanged();
            }
        }

        public string ErrorMessage
        {
            get;

            set
            {
                field = value;
                OnPropertyChanged();
            }
        } = string.Empty;
    }
}
