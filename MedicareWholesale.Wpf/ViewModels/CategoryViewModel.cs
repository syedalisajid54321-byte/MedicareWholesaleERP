using MedicareWholesale.Wpf.Models;
using MedicareWholesale.Wpf.Services;
using System.Collections.ObjectModel;
using System.Threading.Tasks;

namespace MedicareWholesale.Wpf.ViewModels
{
    public sealed class CategoryViewModel : ModuleViewModelBase
    {
        private readonly CategoryService _service;
        private Category? _selectedCategory;
        private string _name = string.Empty;
        private string _description = string.Empty;
        private string _searchText = string.Empty;
        private bool _includeInactive;

        public CategoryViewModel(
            CategoryService service,
            CurrentUserContext userContext,
            PermissionService permissionService)
            : base(userContext, permissionService)
        {
            _service = service;
            Categories = new ObservableCollection<Category>();

            RefreshCommand = new AsyncRelayCommand(_ => LoadAsync(), _ => !IsBusy);
            SearchCommand = new AsyncRelayCommand(_ => LoadAsync(), _ => !IsBusy);
            ClearFiltersCommand = new RelayCommand(_ => ClearFilters(), _ => !IsBusy);
            NewCommand = new RelayCommand(_ => StartNew(), _ => CanManage && !IsBusy);
            SaveCommand = new AsyncRelayCommand(_ => SaveAsync(), _ => CanManage && !IsBusy);
            ActivateCommand = new AsyncRelayCommand(
                _ => SetActiveAsync(true),
                _ => CanManage && !IsBusy && SelectedCategory is { IsActive: false });
            DeactivateCommand = new AsyncRelayCommand(
                _ => SetActiveAsync(false),
                _ => CanManage && !IsBusy && SelectedCategory is { IsActive: true });
        }

        public ObservableCollection<Category> Categories { get; }

        public bool CanManage => PermissionService.Can("categories.manage");

        public bool IsEditing => SelectedCategory is not null;

        public Category? SelectedCategory
        {
            get => _selectedCategory;
            set
            {
                if (SetProperty(ref _selectedCategory, value))
                {
                    LoadFormFromSelection();
                    OnPropertyChanged(nameof(IsEditing));
                    RaiseCommandStates();
                }
            }
        }

        public string Name
        {
            get => _name;
            set => SetProperty(ref _name, value ?? string.Empty);
        }

        public string Description
        {
            get => _description;
            set => SetProperty(ref _description, value ?? string.Empty);
        }

        public string SearchText
        {
            get => _searchText;
            set => SetProperty(ref _searchText, value ?? string.Empty);
        }

        public bool IncludeInactive
        {
            get => _includeInactive;
            set => SetProperty(ref _includeInactive, value);
        }

        public AsyncRelayCommand RefreshCommand { get; }
        public AsyncRelayCommand SearchCommand { get; }
        public RelayCommand ClearFiltersCommand { get; }
        public RelayCommand NewCommand { get; }
        public AsyncRelayCommand SaveCommand { get; }
        public AsyncRelayCommand ActivateCommand { get; }
        public AsyncRelayCommand DeactivateCommand { get; }

        public async Task LoadAsync()
        {
            if (!ResolveActiveCompany())
            {
                SetStatus("Select an active company in the main window to manage categories.", isError: true);
                return;
            }

            try
            {
                IsLoading = true;
                SetStatus("Loading categories...");

                var items = await _service.SearchAsync(
                    CompanyId, SearchText, IncludeInactive);

                Categories.Clear();
                foreach (Category item in items)
                {
                    Categories.Add(item);
                }

                StartNew();
                SetStatus($"{Categories.Count} categor{(Categories.Count == 1 ? "y" : "ies")} loaded for {CompanyName}.");
            }
            catch (System.Exception ex)
            {
                HandleException(ex);
            }
            finally
            {
                IsLoading = false;
                RaiseCommandStates();
            }
        }

        private void ClearFilters()
        {
            SearchText = string.Empty;
            IncludeInactive = false;
            _ = LoadAsync();
        }

        private void StartNew()
        {
            SelectedCategory = null;
            Name = string.Empty;
            Description = string.Empty;
            SetStatus("Enter a category name and save.");
        }

        private async Task SaveAsync()
        {
            if (!HasActiveCompany)
            {
                SetStatus("Select an active company first.", isError: true);
                return;
            }

            if (string.IsNullOrWhiteSpace(Name))
            {
                SetStatus("Category name is required.", isError: true);
                return;
            }

            try
            {
                IsSaving = true;

                var input = new Category
                {
                    Id = SelectedCategory?.Id ?? 0,
                    RowVersion = SelectedCategory?.RowVersion,
                    Name = Name,
                    Description = Description
                };

                ServiceResult<Category> result = SelectedCategory is null
                    ? await _service.CreateAsync(CompanyId, input)
                    : await _service.UpdateAsync(CompanyId, input);

                if (!result.Success)
                {
                    SetStatus(result.Message, isError: true);
                    return;
                }

                StartNew();
                await LoadAsync();
                SetStatus(result.Message);
            }
            catch (System.Exception ex)
            {
                HandleException(ex);
            }
            finally
            {
                IsSaving = false;
                RaiseCommandStates();
            }
        }

        private async Task SetActiveAsync(bool isActive)
        {
            if (SelectedCategory is null)
            {
                return;
            }

            try
            {
                IsSaving = true;
                ServiceResult<Category> result =
                    await _service.SetActiveAsync(CompanyId, SelectedCategory.Id, isActive);

                if (!result.Success)
                {
                    SetStatus(result.Message, isError: true);
                    return;
                }

                await LoadAsync();
                SetStatus(result.Message);
            }
            catch (System.Exception ex)
            {
                HandleException(ex);
            }
            finally
            {
                IsSaving = false;
                RaiseCommandStates();
            }
        }

        private void LoadFormFromSelection()
        {
            if (SelectedCategory is null)
            {
                return;
            }

            Name = SelectedCategory.Name;
            Description = SelectedCategory.Description ?? string.Empty;
        }

        protected override void RaiseCommandStates()
        {
            RefreshCommand.RaiseCanExecuteChanged();
            SearchCommand.RaiseCanExecuteChanged();
            ClearFiltersCommand.RaiseCanExecuteChanged();
            NewCommand.RaiseCanExecuteChanged();
            SaveCommand.RaiseCanExecuteChanged();
            ActivateCommand.RaiseCanExecuteChanged();
            DeactivateCommand.RaiseCanExecuteChanged();
        }
    }
}
