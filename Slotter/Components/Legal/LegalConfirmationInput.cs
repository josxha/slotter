using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.Localization;
using Slotter.Authentication;
using Slotter.Legal;
using Slotter.Resources;

namespace Slotter.Components.Legal;

/// <summary>Checkbox values of a form that creates an account (registration, first LDAP or OIDC sign-in).</summary>
public interface ILegalConfirmationInput
{
    bool AcceptTerms { get; set; }

    bool ConfirmPrivacyPolicy { get; set; }
}

public static class LegalConfirmation
{
    /// <summary>
    /// Adds an error at each checkbox that is shown (its document is configured) but not ticked. Returns whether all shown
    /// checkboxes are ticked.
    /// </summary>
    public static bool Validate(LegalDocuments documents, ILegalConfirmationInput input, ValidationMessageStore messages,
        IStringLocalizer<AppStrings> localizer)
    {
        var valid = true;
        if (documents.HasTermsOfUse && !input.AcceptTerms)
        {
            messages.Add(new FieldIdentifier(input, nameof(ILegalConfirmationInput.AcceptTerms)), localizer["Legal_AcceptTerms_Required"]);
            valid = false;
        }

        if (documents.HasPrivacyPolicy && !input.ConfirmPrivacyPolicy)
        {
            messages.Add(new FieldIdentifier(input, nameof(ILegalConfirmationInput.ConfirmPrivacyPolicy)), localizer["Legal_ConfirmPrivacyPolicy_Required"]);
            valid = false;
        }

        return valid;
    }

    /// <summary>When the account accepted the terms and confirmed the privacy policy, for the configured documents.</summary>
    public static LegalConfirmationTimes Times(LegalDocuments documents, DateTime utcNow) =>
        new(documents.HasTermsOfUse ? utcNow : null, documents.HasPrivacyPolicy ? utcNow : null);
}
