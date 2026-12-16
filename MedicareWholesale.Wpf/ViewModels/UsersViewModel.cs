using MedicareWholesale.Wpf.Data;
using MedicareWholesale.Wpf.Models;
using MedicareWholesale.Wpf.Services;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;

namespace MedicareWholesale.Wpf.ViewModels
{
    public sealed class UserListItem
    {
        public int Id { get; set; }
        public string Username { get; set; } = "";
        public string DisplayName { get; set; } = "";
        public string Roles { get; set; } = "";
        public bool IsActive { get; set; }
        public DateTime? LastLoginAt { get; set; }
    }

    public sealed class UsersViewModel : ViewModelBase
    {
        private readonly CurrentUserContext _context;
        private readonly PermissionService _permissionService;
        private readonly PasswordHasher _passwordHasher;
        private UserListItem? _selectedUser;
        private Role? _selectedRole;
        private Company? _selectedCompany;
        private string _editDisplayName = "";
        private string _editUsername = "";
        private string _editPassword = "";
        private string _statusMessage = "";
        private bool _canView = true;
        private bool _canCreate;
        private bool _canEdit;
        private bool _canDelete;

        public UsersViewModel(CurrentUserContext context, PermissionService permissionService, PasswordHasher passwordHasher)
        {
            _context = context; _permissionService = permissionService; _passwordHasher = passwordHasher;
            Users = new ObservableCollection<UserListItem>();
            Roles = new ObservableCollection<Role>();
            Companies = new ObservableCollection<Company>();
            LoginHistory = new ObservableCollection<LoginHistory>();
            RefreshCommand = new AsyncRelayCommand(_ => LoadAsync());
            CreateUserCommand = new AsyncRelayCommand(_ => CreateUserAsync());
            ResetPasswordCommand = new AsyncRelayCommand(_ => ResetPasswordAsync());
            SaveAccessCommand = new AsyncRelayCommand(_ => SaveAccessAsync());
            ToggleActiveCommand = new AsyncRelayCommand(_ => ToggleActiveAsync());
        }

        public ObservableCollection<UserListItem> Users { get; }
        public ObservableCollection<Role> Roles { get; }
        public ObservableCollection<Company> Companies { get; }
        public ObservableCollection<LoginHistory> LoginHistory { get; }
        public UserListItem? SelectedUser { get => _selectedUser; set { if (SetProperty(ref _selectedUser, value)) OnSelectedUserChanged(); } }
        public Role? SelectedRole { get => _selectedRole; set => SetProperty(ref _selectedRole, value); }
        public Company? SelectedCompany { get => _selectedCompany; set => SetProperty(ref _selectedCompany, value); }
        public string EditDisplayName { get => _editDisplayName; set => SetProperty(ref _editDisplayName, value); }
        public string EditUsername { get => _editUsername; set => SetProperty(ref _editUsername, value); }
        public string EditPassword { get => _editPassword; set => _editPassword = value; }
        public string StatusMessage { get => _statusMessage; private set => SetProperty(ref _statusMessage, value); }
        public bool CanView { get => _canView; set => SetProperty(ref _canView, value); }
        public bool CanCreate { get => _canCreate; set => SetProperty(ref _canCreate, value); }
        public bool CanEdit { get => _canEdit; set => SetProperty(ref _canEdit, value); }
        public bool CanDelete { get => _canDelete; set => SetProperty(ref _canDelete, value); }

        public AsyncRelayCommand RefreshCommand { get; }
        public AsyncRelayCommand CreateUserCommand { get; }
        public AsyncRelayCommand ResetPasswordCommand { get; }
        public AsyncRelayCommand SaveAccessCommand { get; }
        public AsyncRelayCommand ToggleActiveCommand { get; }

        public async Task LoadAsync()
        {
            _permissionService.EnsurePermission("users.view");
            using var db = new AppDbContext();
            var users = await db.Users.Where(u => !u.IsDeleted).Include(u => u.UserRoles).ThenInclude(ur => ur.Role).OrderBy(u => u.Username).ToListAsync();
            Users.Clear();
            foreach (var u in users) Users.Add(new UserListItem { Id = u.Id, Username = u.Username, DisplayName = u.DisplayName, Roles = string.Join(", ", u.UserRoles.Select(r => r.Role.Name)), IsActive = u.IsActive, LastLoginAt = u.LastLoginAt });

            var roles = await db.Roles.OrderBy(r => r.Name).ToListAsync();
            Roles.Clear(); foreach (var r in roles) Roles.Add(r);
            var companies = await db.Companies.OrderBy(c => c.CompanyName).ToListAsync();
            Companies.Clear(); foreach (var c in companies) Companies.Add(c);

            var history = await db.LoginHistory.OrderByDescending(h => h.OccurredAtUtc).Take(50).ToListAsync();
            LoginHistory.Clear(); foreach (var h in history) LoginHistory.Add(h);
            if (SelectedRole is null) SelectedRole = Roles.FirstOrDefault();
            if (SelectedCompany is null) SelectedCompany = Companies.FirstOrDefault();
        }

        private async Task CreateUserAsync()
        {
            try
            {
                _permissionService.EnsurePermission("users.manage");
                if (string.IsNullOrWhiteSpace(EditDisplayName) || string.IsNullOrWhiteSpace(EditUsername)) { StatusMessage = "Display name and username are required."; return; }
                PasswordHasher.ValidatePasswordForPolicy(EditPassword);
                if (SelectedRole is null) { StatusMessage = "Select a role."; return; }

                using var db = new AppDbContext();
                await using var tx = await db.Database.BeginTransactionAsync();
                var normalized = AuthenticationService.NormalizeUsername(EditUsername);
                if (await db.Users.AnyAsync(u => u.NormalizedUsername == normalized)) { StatusMessage = "Username already exists."; return; }

                var now = DateTime.UtcNow;
                var user = new User { DisplayName = EditDisplayName.Trim(), Username = EditUsername.Trim(), NormalizedUsername = normalized, PasswordHash = _passwordHasher.HashPassword(EditPassword), IsActive = true, IsDeleted = false, CreatedAt = now, UpdatedAt = now };
                db.Users.Add(user); await db.SaveChangesAsync();
                db.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = SelectedRole.Id });
                if (SelectedCompany is not null && !await IsGlobalRoleAsync(db, SelectedRole.Id))
                {
                    db.UserCompanyAccess.Add(new UserCompanyAccess { UserId = user.Id, CompanyId = SelectedCompany.Id, CanView = CanView, CanCreate = CanCreate, CanEdit = CanEdit, CanDelete = CanDelete, CreatedAt = now });
                }
                await db.SaveChangesAsync();
                await tx.CommitAsync();
                StatusMessage = "User created.";
                EditPassword = string.Empty;
                await LoadAsync();
            }
            catch (Exception ex) { StatusMessage = ex.Message; }
        }

        private async Task ResetPasswordAsync()
        {
            try
            {
                _permissionService.EnsurePermission("users.manage");
                if (SelectedUser is null) { StatusMessage = "Select a user."; return; }
                PasswordHasher.ValidatePasswordForPolicy(EditPassword);
                using var db = new AppDbContext();
                var user = await db.Users.SingleAsync(u => u.Id == SelectedUser.Id);
                user.PasswordHash = _passwordHasher.HashPassword(EditPassword);
                user.FailedLoginCount = 0; user.LockoutEndUtc = null; user.UpdatedAt = DateTime.UtcNow;
                await db.SaveChangesAsync();
                StatusMessage = "Password reset.";
                EditPassword = string.Empty;
            }
            catch (Exception ex) { StatusMessage = ex.Message; }
        }

        private async Task SaveAccessAsync()
        {
            try
            {
                _permissionService.EnsurePermission("users.manage");
                if (SelectedUser is null || SelectedRole is null) { StatusMessage = "Select a user and role."; return; }
                using var db = new AppDbContext();
                var user = await db.Users.Include(u => u.UserRoles).SingleAsync(u => u.Id == SelectedUser.Id);
                user.UserRoles.Clear();
                user.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = SelectedRole.Id });
                var existing = await db.UserCompanyAccess.Where(x => x.UserId == user.Id).ToListAsync();
                db.UserCompanyAccess.RemoveRange(existing);
                if (SelectedCompany is not null && !await IsGlobalRoleAsync(db, SelectedRole.Id))
                {
                    db.UserCompanyAccess.Add(new UserCompanyAccess { UserId = user.Id, CompanyId = SelectedCompany.Id, CanView = CanView, CanCreate = CanCreate, CanEdit = CanEdit, CanDelete = CanDelete, CreatedAt = DateTime.UtcNow });
                }
                user.UpdatedAt = DateTime.UtcNow;
                await db.SaveChangesAsync();
                StatusMessage = "Role/company access saved.";
                await LoadAsync();
            }
            catch (Exception ex) { StatusMessage = ex.Message; }
        }

        private async Task ToggleActiveAsync()
        {
            try
            {
                _permissionService.EnsurePermission("users.manage");
                if (SelectedUser is null) { StatusMessage = "Select a user."; return; }
                using var db = new AppDbContext();
                var user = await db.Users.Include(u => u.UserRoles).ThenInclude(ur => ur.Role).SingleAsync(u => u.Id == SelectedUser.Id);
                if (user.IsActive)
                {
                    bool isAdmin = user.UserRoles.Any(ur => ur.Role.Name == "Administrator");
                    if (isAdmin)
                    {
                        int otherActiveAdmins = await db.Users.Where(u => u.Id != user.Id && u.IsActive && !u.IsDeleted && u.UserRoles.Any(ur => ur.Role.Name == "Administrator")).CountAsync();
                        if (otherActiveAdmins == 0) { StatusMessage = "Cannot deactivate the last active administrator."; return; }
                    }
                }
                user.IsActive = !user.IsActive; user.UpdatedAt = DateTime.UtcNow;
                await db.SaveChangesAsync();
                StatusMessage = user.IsActive ? "User activated." : "User deactivated.";
                await LoadAsync();
            }
            catch (Exception ex) { StatusMessage = ex.Message; }
        }

        private void OnSelectedUserChanged()
        {
            if (SelectedUser is null) return;
            EditDisplayName = SelectedUser.DisplayName;
            EditUsername = SelectedUser.Username;
            StatusMessage = $"Selected user: {SelectedUser.Username}";
        }

        private static async Task<bool> IsGlobalRoleAsync(AppDbContext db, int roleId)
            => await db.Roles.AnyAsync(r => r.Id == roleId && r.IsGlobalAdmin);
    }
}
