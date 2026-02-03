using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Runtime.CompilerServices;
using TransLearn.Data.DAO;
using TransLearn.Data.Models;
namespace TransLearn.ViewModels
{
    public class TimelineViewModel : INotifyPropertyChanged
    {
        private readonly RawTranslationDataDAO _rawDataDAO;
        private ObservableCollection<TimelineGroup> _timelineGroups;
        private bool _isLoading;

        public ObservableCollection<TimelineGroup> TimelineGroups
        {
            get => _timelineGroups;
            set { _timelineGroups = value; OnPropertyChanged(); }
        }

        public bool IsLoading
        {
            get => _isLoading;
            set { _isLoading = value; OnPropertyChanged(); }
        }

        public TimelineViewModel()
        {
            _rawDataDAO = new RawTranslationDataDAO();
            TimelineGroups = new ObservableCollection<TimelineGroup>();
        }

        public async Task LoadTimelineAsync()
        {
            IsLoading = true;
            try
            {
                var rawData = await _rawDataDAO.GetAllAsync();

                var groups = rawData
                    .GroupBy(x => x.Timestamp.Date)
                    .OrderByDescending(g => g.Key)
                    .Select(g => new TimelineGroup
                    {
                        DisplayDate = g.Key.ToString("yyyy-MM-dd"),
                        Cards = new ObservableCollection<TimelineItem>(
                            g.Select(item => new TimelineItem
                            {
                                OriginalText = item.SourceText,
                                TranslatedText = item.TranslatedText,
                                ScreenshotPath = item.ScreenshotPath,
                                Timestamp = item.Timestamp
                            }))
                    });

                TimelineGroups = new ObservableCollection<TimelineGroup>(groups);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error: {ex.Message}");
            }
            finally
            {
                IsLoading = false;
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string name = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }

    public class TimelineGroup
    {
        public string DisplayDate { get; set; }
        public ObservableCollection<TimelineItem> Cards { get; set; }
    }

    public class TimelineItem
    {
        public string OriginalText { get; set; }
        public string TranslatedText { get; set; }
        public string ScreenshotPath { get; set; }
        public DateTime Timestamp { get; set; }

        public string ThumbnailPath => ScreenshotPath;
        public string PreviewText => TranslatedText;
    }
}