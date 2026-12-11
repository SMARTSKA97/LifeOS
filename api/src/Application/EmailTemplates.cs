using System.Net;

namespace LifeOS.Identity.Application;

internal static class EmailTemplates
{
    public static string RegistrationOtp(string name, string otp)
    {
        var encodedName = WebUtility.HtmlEncode(name);
        return Shell(
            "Verify your email",
            $"""
            <p style="margin:0 0 16px;color:#c7dde7;font-size:15px;line-height:1.6;">
              Hello <strong style="color:#ffffff;">{encodedName}</strong>, welcome to LifeOS. Enter the verification code below to finish creating your account.
            </p>
            {OtpBox(otp)}
            <p style="margin:0;text-align:center;color:#9ab2c4;font-size:13px;">
              This code expires in <strong style="color:#64e3b5;">10 minutes</strong>.
            </p>
            """,
            "If you did not request this account, you can safely ignore this email.");
    }

    public static string PasswordResetOtp(string otp) =>
        Shell(
            "Reset your password",
            $"""
            <p style="margin:0 0 16px;color:#c7dde7;font-size:15px;line-height:1.6;">
              We received a request to reset your LifeOS password. Enter the one-time code below to continue.
            </p>
            {OtpBox(otp)}
            <p style="margin:0;text-align:center;color:#9ab2c4;font-size:13px;">
              This code expires in <strong style="color:#64e3b5;">10 minutes</strong>.
            </p>
            """,
            "If you did not request a password reset, you can ignore this email. Your password has not changed.");

    private static string OtpBox(string otp) =>
        $"""
        <div style="text-align:center;margin:26px 0;">
          <div style="display:inline-block;padding:18px 34px;border-radius:14px;border:1px solid #2b6e5c;background:#102b2b;font-size:34px;font-weight:700;letter-spacing:8px;color:#64e3b5;font-family:'Segoe UI',Arial,sans-serif;">
            {WebUtility.HtmlEncode(otp)}
          </div>
        </div>
        """;

    private static string Shell(string heading, string body, string notice) =>
        $"""
        <!doctype html>
        <html lang="en">
        <head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"></head>
        <body style="margin:0;padding:0;background:#0c1522;font-family:'Segoe UI',Arial,sans-serif;">
          <div style="max-width:520px;margin:0 auto;padding:36px 20px;">
            <div style="background:#132132;border:1px solid #2b4053;border-radius:20px;padding:32px;">
              <p style="margin:0 0 6px;color:#64e3b5;font-size:12px;font-weight:700;letter-spacing:1.8px;text-transform:uppercase;">LifeOS</p>
              <h1 style="margin:0 0 16px;color:#ecf5fb;font-size:22px;font-weight:700;">{WebUtility.HtmlEncode(heading)}</h1>
              {body}
              <div style="margin-top:24px;padding:14px 16px;border-radius:12px;background:#192b3e;border:1px solid #2b4053;">
                <p style="margin:0;color:#adbfcd;font-size:13px;line-height:1.5;">{WebUtility.HtmlEncode(notice)}</p>
              </div>
            </div>
            <p style="margin:20px 0 0;text-align:center;color:#6c8294;font-size:12px;">&copy; {DateTime.UtcNow.Year} LifeOS</p>
          </div>
        </body>
        </html>
        """;
}
