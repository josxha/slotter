using Slotter.Data;

namespace Slotter.Authentication;

/// <summary>When a new account accepted the terms of use and confirmed the privacy policy (UTC); null for documents not configured.</summary>
public sealed record LegalConfirmationTimes(DateTime? TermsAcceptedAt, DateTime? PrivacyPolicyConfirmedAt)
{
    public void ApplyTo(ApplicationUser user)
    {
        user.TermsAcceptedAt = TermsAcceptedAt;
        user.PrivacyPolicyConfirmedAt = PrivacyPolicyConfirmedAt;
    }
}
