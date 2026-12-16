namespace MedicareWholesale.Wpf.Services
{
    public sealed class PermissionService
    {
        private readonly CurrentUserContext _context;
        public PermissionService(CurrentUserContext context) { _context = context; }

        /// <summary>
        /// Read-only access to the authenticated user snapshot. Used by services that need to
        /// record audit actors or enforce company-level access without replacing the
        /// authoritative permission boundary.
        /// </summary>
        public CurrentUserContext Context => _context;

        public void EnsurePermission(string permissionCode)
        {
            if (!_context.IsAuthenticated)
                throw new InvalidOperationException("Authentication is required.");
            if (!_context.HasPermission(permissionCode))
                throw new InvalidOperationException("You do not have permission to perform this action.");
        }

        public bool Can(string permissionCode) => _context.IsAuthenticated && _context.HasPermission(permissionCode);
    }
}
