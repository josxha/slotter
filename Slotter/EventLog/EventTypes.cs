namespace Slotter.EventLog;

/// <summary>
/// Event types per category. Display text comes from resx key <c>Event_{Category}_{Type}</c>.
/// </summary>
public static class EventTypes
{
    public static class Authentication
    {
        public const string SignInSucceeded = "SignInSucceeded";
        public const string SignInFailed = "SignInFailed";
        public const string LockedOut = "LockedOut";
        public const string AccountCreated = "AccountCreated";
        public const string AccountDeleted = "AccountDeleted";
        public const string AccountChanged = "AccountChanged";
        public const string PasswordSetByAdmin = "PasswordSetByAdmin";
        public const string SetPasswordEmailSent = "SetPasswordEmailSent";
        public const string AccountDeactivated = "AccountDeactivated";
        public const string AccountReactivated = "AccountReactivated";
        public const string CalendarFeedCreated = "CalendarFeedCreated";
        public const string CalendarFeedReset = "CalendarFeedReset";
        public const string CalendarFeedTurnedOff = "CalendarFeedTurnedOff";
        public const string ViewAsRolesStarted = "ViewAsRolesStarted";
        public const string ViewAsUserStarted = "ViewAsUserStarted";
        public const string ViewEnded = "ViewEnded";
    }

    public static class Roles
    {
        public const string Created = "Created";
        public const string Renamed = "Renamed";
        public const string PermissionsChanged = "PermissionsChanged";
        public const string Deleted = "Deleted";
        public const string MemberAdded = "MemberAdded";
        public const string MemberRemoved = "MemberRemoved";
    }

    public static class OpeningHours
    {
        public const string ScheduleCreated = "ScheduleCreated";
        public const string ScheduleChanged = "ScheduleChanged";
        public const string ScheduleDeleted = "ScheduleDeleted";
    }

    public static class Resources
    {
        public const string Created = "Created";
        public const string Changed = "Changed";
        public const string Deleted = "Deleted";
        public const string GroupCreated = "GroupCreated";
        public const string GroupChanged = "GroupChanged";
        public const string GroupDeleted = "GroupDeleted";
        public const string OptionCreated = "OptionCreated";
        public const string OptionChanged = "OptionChanged";
        public const string OptionDeleted = "OptionDeleted";
        public const string FieldCreated = "FieldCreated";
        public const string FieldChanged = "FieldChanged";
        public const string FieldDeleted = "FieldDeleted";
        public const string BlockedTimeCreated = "BlockedTimeCreated";
        public const string BlockedTimeChanged = "BlockedTimeChanged";
        public const string BlockedTimeDeleted = "BlockedTimeDeleted";
        public const string EventCreated = "EventCreated";
        public const string EventChanged = "EventChanged";
        public const string EventCancelled = "EventCancelled";
        public const string EventCancelledAutomatically = "EventCancelledAutomatically";
        public const string EventDeleted = "EventDeleted";
        public const string EventTemplateCreated = "EventTemplateCreated";
        public const string EventTemplateChanged = "EventTemplateChanged";
        public const string EventTemplateDeleted = "EventTemplateDeleted";
        public const string RegistrationCreated = "RegistrationCreated";
        public const string RegistrationCancelled = "RegistrationCancelled";
        public const string ParticipantCompleted = "ParticipantCompleted";
        public const string WaitingListJoined = "WaitingListJoined";
        public const string WaitingListLeft = "WaitingListLeft";

        /// <summary>The waiting-list entry ended because the user registered.</summary>
        public const string WaitingListRegistered = "WaitingListRegistered";

        /// <summary>Only in entries written before the waiting list notified of free places instead of registering waiting users.</summary>
        public const string WaitingListPromoted = "WaitingListPromoted";
        public const string WaitingListNotified = "WaitingListNotified";
    }

    public static class Bookings
    {
        public const string Created = "Created";
        public const string Changed = "Changed";
        public const string Cancelled = "Cancelled";
        public const string Completed = "Completed";
        public const string PaymentChanged = "PaymentChanged";
    }

    public static class System
    {
        public const string UnhandledException = "UnhandledException";
        public const string DataCleanedUp = "DataCleanedUp";
        public const string BackupCreated = "BackupCreated";
        public const string BackupFailed = "BackupFailed";
        public const string BackupDownloaded = "BackupDownloaded";
        public const string BackupDeleted = "BackupDeleted";
        public const string BackupRestored = "BackupRestored";
        public const string RestoreFailed = "RestoreFailed";
        public const string BackupScheduleChanged = "BackupScheduleChanged";
        public const string EmailTemplateChanged = "EmailTemplateChanged";
        public const string EmailTemplateReset = "EmailTemplateReset";
    }

    public static class Announcements
    {
        public const string Created = "Created";
        public const string Changed = "Changed";
        public const string Deleted = "Deleted";
        public const string Sent = "Sent";
    }

    public static class Wiki
    {
        public const string Created = "Created";
        public const string Changed = "Changed";
        public const string Restored = "Restored";
        public const string Deleted = "Deleted";
    }

    public static class Projects
    {
        public const string Created = "Created";
        public const string Rebuilt = "Rebuilt";
        public const string Changed = "Changed";
        public const string Restored = "Restored";
        public const string Deleted = "Deleted";
        public const string MemberAdded = "MemberAdded";
        public const string MemberRemoved = "MemberRemoved";
    }

    public static class Quizzes
    {
        public const string PoolCreated = "PoolCreated";
        public const string PoolChanged = "PoolChanged";
        public const string PoolDeleted = "PoolDeleted";
        public const string QuestionCreated = "QuestionCreated";
        public const string QuestionChanged = "QuestionChanged";
        public const string QuestionDeleted = "QuestionDeleted";
        public const string Created = "Created";
        public const string Changed = "Changed";
        public const string Deleted = "Deleted";
        public const string AttemptDeleted = "AttemptDeleted";
    }

    public static class Budgets
    {
        public const string Created = "Created";
        public const string Changed = "Changed";
        public const string Deleted = "Deleted";
    }

    public static class Wallets
    {
        public const string Credited = "Credited";
        public const string Debited = "Debited";
        public const string Payment = "Payment";
        public const string Refund = "Refund";
    }

    public static class Email
    {
        public const string DeliveryFailed = "DeliveryFailed";
    }
}

/// <summary>Keys in <see cref="EventLogEntry.Details"/>. Labels come from resx key <c>EventDetail_{Key}</c>.</summary>
public static class EventDetailKeys
{
    public const string Method = "Method";
    public const string UserName = "UserName";

    /// <summary>Id of the account named in <see cref="UserName"/>; lets account deletion find the entry after a rename.</summary>
    public const string UserId = "UserId";
    public const string Reason = "Reason";
    public const string Role = "Role";

    /// <summary>Role names of a view as roles, separated by ", ".</summary>
    public const string Roles = "Roles";
    public const string OldName = "OldName";
    public const string Permissions = "Permissions";
    public const string AddedPermissions = "AddedPermissions";
    public const string RemovedPermissions = "RemovedPermissions";
    public const string Members = "Members";
    public const string Path = "Path";
    public const string ExceptionType = "ExceptionType";
    public const string Invitation = "Invitation";
    public const string Fields = "Fields";
    public const string OwnedData = "OwnedData";
    public const string EmailType = "EmailType";
    public const string Interval = "Interval";

    /// <summary>Money amount with 2 decimals, invariant culture.</summary>
    public const string Amount = "Amount";

    /// <summary>Free-text reason of a blocked time (not a code like <see cref="Reason"/>).</summary>
    public const string BlockReason = "BlockReason";

    /// <summary>"Field: old → new" entries separated by "; ".</summary>
    public const string Changes = "Changes";

    /// <summary>Resource names of an event with how it occupies them, separated by ", ".</summary>
    public const string Resources = "Resources";

    /// <summary>Free-text reason of an event cancellation.</summary>
    public const string CancellationReason = "CancellationReason";

    /// <summary>Data cleanup: section, mode (codes with <c>EventValue_</c> resx keys), cutoff date (yyyy-MM-dd) and affected records.</summary>
    public const string Section = "Section";
    public const string Mode = "Mode";

    /// <summary>New payment status, a <see cref="Payments.PaymentStatus"/> name.</summary>
    public const string Payment = "Payment";
    public const string Cutoff = "Cutoff";
    public const string Count = "Count";

    /// <summary>Backups: file name, kind (code), sections, encryption of a download (code), restored records per section, schedule summary, error text.</summary>
    public const string Backup = "Backup";
    public const string Kind = "Kind";
    public const string Sections = "Sections";
    public const string Encryption = "Encryption";
    public const string Counts = "Counts";
    public const string Schedule = "Schedule";
    public const string Error = "Error";

    /// <summary>UI culture code, e.g. <c>de</c>; shown through resx <c>EventValue_{Code}</c>.</summary>
    public const string Language = "Language";
}

/// <summary>Values of <see cref="EventDetailKeys.Method"/>.</summary>
public static class SignInMethods
{
    public const string Local = "Local";
    public const string Ldap = "Ldap";
    public const string Oidc = "Oidc";
}

/// <summary>Values of <see cref="EventDetailKeys.Reason"/> for failed sign-ins.</summary>
public static class SignInFailureReasons
{
    public const string UnknownUser = "UnknownUser";
    public const string WrongPassword = "WrongPassword";
    public const string LdapRejected = "LdapRejected";

    /// <summary>The LDAP directory could not be reached and there is no local account to fall back to.</summary>
    public const string LdapUnavailable = "LdapUnavailable";
    public const string WrongCode = "WrongCode";
    public const string NotAllowed = "NotAllowed";
    public const string Deactivated = "Deactivated";

    /// <summary>Password stored in Slotter while <c>Accounts:AllowLocalSignIn</c> is false.</summary>
    public const string LocalSignInDisabled = "LocalSignInDisabled";

    /// <summary>The OIDC provider returned an error or the user cancelled sign-in there.</summary>
    public const string ProviderError = "ProviderError";

    /// <summary>The OIDC provider returned neither the user name claim nor the email claim.</summary>
    public const string MissingClaims = "MissingClaims";

    /// <summary>User name or email from the OIDC provider belongs to another account.</summary>
    public const string AccountConflict = "AccountConflict";
}
