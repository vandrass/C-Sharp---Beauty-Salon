using System.Globalization;
using BeautySalon.Domain.Common;

namespace BeautySalon.Infrastructure.Email;

/// <summary>
/// Email wording per language (ADR 0013). Placeholders are positional: {0}, {1}… Every language has every text;
/// a unit test checks that the placeholders match English.
/// </summary>
internal sealed record EmailText
{
    public required string Hi { get; init; }                    // {0} name
    public required string ReceiptSubject { get; init; }        // {0} number, {1} salon
    public required string ReceiptBody { get; init; }           // {0} number, {1} total
    public required string ResetSubject { get; init; }          // {0} salon
    public required string ResetBody { get; init; }             // {0} salon
    public required string ResetButton { get; init; }
    public required string ResetNote { get; init; }
    public required string InviteSubject { get; init; }         // {0} salon
    public required string InviteBody { get; init; }            // {0} inviter, {1} salon, {2} role
    public required string InviteButton { get; init; }
    public required string InviteNote { get; init; }
    public required string ConfirmSubject { get; init; }        // {0} salon
    public required string ConfirmBody { get; init; }           // {0} salon
    public required string ConfirmButton { get; init; }
    public required string ConfirmNote { get; init; }
    public required string ExistsSubject { get; init; }         // {0} salon
    public required string ExistsBody { get; init; }            // {0} salon
    public required string SignIn { get; init; }
    public required string ForgotPassword { get; init; }
    public required string ResetItHere { get; init; }
    public required string ExistsNote { get; init; }
    public required string BookedIntro { get; init; }
    public required string RequestedIntro { get; init; }
    public required string BookedSubject { get; init; }         // {0} service, {1} when
    public required string RequestedSubject { get; init; }      // {0} service
    public required string ConfirmedIntro { get; init; }
    public required string DeclinedIntro { get; init; }
    public required string DeclinedReasonIntro { get; init; }   // {0} reason
    public required string ConfirmedSubject { get; init; }      // {0} service, {1} when
    public required string DeclinedSubject { get; init; }       // {0} service
    public required string BookAnotherTime { get; init; }
    public required string ReminderSubject { get; init; }       // {0} service, {1} when
    public required string ReminderIntro { get; init; }
    public required string ReminderCancel { get; init; }
    public required string MyAppointments { get; init; }
    public required string ManageAppointments { get; init; }
    public required string Service { get; init; }
    public required string When { get; init; }
    public required string With { get; init; }
    public required string Price { get; init; }
    public required IReadOnlyDictionary<string, string> Roles { get; init; }

    public required CultureInfo Culture { get; init; }
    public bool RightToLeft => Culture.TextInfo.IsRightToLeft;

    /// <summary>Email clients (Outlook) ignore logical CSS properties, so padding is set per direction.</summary>
    public string LabelPadding => RightToLeft ? "4px 0 4px 12px" : "4px 12px 4px 0";

    public static EmailText For(string? language) => language switch
    {
        Languages.Hebrew => Hebrew,
        Languages.Russian => Russian,
        _ => English,
    };

    public static EmailText English { get; } = new()
    {
        Culture = CultureInfo.GetCultureInfo("en-GB"),
        Hi = "Hi {0},",
        ReceiptSubject = "Your receipt {0} from {1}",
        ReceiptBody = "Thank you for your visit. Your receipt {0} for {1} is attached.",
        ResetSubject = "Reset your {0} password",
        ResetBody = "Someone asked to reset the password for your {0} account. If it was you, choose a new password:",
        ResetButton = "Choose a new password",
        ResetNote = "The link works for 1 day. If you didn't ask for this, ignore this email; your password stays the same.",
        InviteSubject = "You're invited to {0}",
        InviteBody = "{0} invited you to the {1} back office as {2}.",
        InviteButton = "Accept invitation",
        InviteNote = "The link works for 3 days.",
        ConfirmSubject = "Confirm your email for {0}",
        ConfirmBody = "Welcome to {0}! Confirm your email address to finish creating your account and book online:",
        ConfirmButton = "Confirm my email",
        ConfirmNote = "The link works for 3 days. If you didn't sign up, ignore this email.",
        ExistsSubject = "You already have a {0} account",
        ExistsBody = "Someone tried to create a {0} account with this email address, but you already have one.",
        SignIn = "Sign in",
        ForgotPassword = "Forgot your password?",
        ResetItHere = "Reset it here",
        ExistsNote = "If this wasn't you, ignore this email.",
        BookedIntro = "Your appointment is booked. See you soon!",
        RequestedIntro = "We received your booking request. We'll email you as soon as the salon confirms it.",
        BookedSubject = "Booked: {0}, {1}",
        RequestedSubject = "Booking request: {0}",
        ConfirmedIntro = "Good news: the salon confirmed your appointment.",
        DeclinedIntro = "Sorry, the salon couldn't accept your booking request. Please choose another time.",
        DeclinedReasonIntro = "Sorry, the salon couldn't accept your booking request: {0} Please choose another time.",
        ConfirmedSubject = "Confirmed: {0}, {1}",
        DeclinedSubject = "Not confirmed: {0}",
        BookAnotherTime = "Book another time",
        ReminderSubject = "Reminder: {0}, {1}",
        ReminderIntro = "A reminder of your appointment tomorrow:",
        ReminderCancel = "Can't make it? Please let us know so someone else can have the time.",
        MyAppointments = "My appointments",
        ManageAppointments = "Manage your appointments",
        Service = "Service",
        When = "When",
        With = "With",
        Price = "Price",
        Roles = new Dictionary<string, string>
        {
            ["Owner"] = "Owner",
            ["Manager"] = "Manager",
            ["Receptionist"] = "Receptionist",
            ["Staff"] = "Staff",
        },
    };

    public static EmailText Hebrew { get; } = new()
    {
        Culture = CultureInfo.GetCultureInfo("he-IL"),
        Hi = "שלום {0},",
        ReceiptSubject = "הקבלה שלך {0} מ־{1}",
        ReceiptBody = "תודה על ביקורך. מצורפת הקבלה {0} על סך {1}.",
        ResetSubject = "איפוס הסיסמה שלך ב־{0}",
        ResetBody = "התקבלה בקשה לאפס את הסיסמה של החשבון שלך ב־{0}. אם זה היית את/ה, בחר/י סיסמה חדשה:",
        ResetButton = "בחירת סיסמה חדשה",
        ResetNote = "הקישור תקף ליום אחד. אם לא ביקשת זאת, אפשר להתעלם מהמייל; הסיסמה שלך לא תשתנה.",
        InviteSubject = "הוזמנת ל־{0}",
        InviteBody = "{0} הזמין/ה אותך למערכת הניהול של {1} בתפקיד {2}.",
        InviteButton = "קבלת ההזמנה",
        InviteNote = "הקישור תקף ל־3 ימים.",
        ConfirmSubject = "אימות כתובת המייל שלך ב־{0}",
        ConfirmBody = "ברוכים הבאים ל־{0}! אמת/י את כתובת המייל כדי לסיים את יצירת החשבון ולקבוע תורים אונליין:",
        ConfirmButton = "אימות המייל שלי",
        ConfirmNote = "הקישור תקף ל־3 ימים. אם לא נרשמת, אפשר להתעלם מהמייל.",
        ExistsSubject = "כבר יש לך חשבון ב־{0}",
        ExistsBody = "מישהו ניסה ליצור חשבון ב־{0} עם כתובת המייל הזו, אבל כבר יש לך חשבון.",
        SignIn = "כניסה",
        ForgotPassword = "שכחת את הסיסמה?",
        ResetItHere = "לאיפוס כאן",
        ExistsNote = "אם זה לא היית את/ה, אפשר להתעלם מהמייל.",
        BookedIntro = "התור שלך נקבע. נתראה בקרוב!",
        RequestedIntro = "קיבלנו את בקשת התור שלך. נשלח לך מייל ברגע שהסלון יאשר אותה.",
        BookedSubject = "נקבע תור: {0}, {1}",
        RequestedSubject = "בקשת תור: {0}",
        ConfirmedIntro = "חדשות טובות: הסלון אישר את התור שלך.",
        DeclinedIntro = "מצטערים, הסלון לא יכול לקבל את בקשת התור שלך. אנא בחר/י מועד אחר.",
        DeclinedReasonIntro = "מצטערים, הסלון לא יכול לקבל את בקשת התור שלך: {0} אנא בחר/י מועד אחר.",
        ConfirmedSubject = "התור אושר: {0}, {1}",
        DeclinedSubject = "התור לא אושר: {0}",
        BookAnotherTime = "קביעת מועד אחר",
        ReminderSubject = "תזכורת: {0}, {1}",
        ReminderIntro = "תזכורת לתור שלך מחר:",
        ReminderCancel = "לא מסתדר לך? נשמח אם תודיע/י לנו, כדי שמישהו אחר יוכל לקבל את התור.",
        MyAppointments = "התורים שלי",
        ManageAppointments = "ניהול התורים שלך",
        Service = "שירות",
        When = "מתי",
        With = "אצל",
        Price = "מחיר",
        Roles = new Dictionary<string, string>
        {
            ["Owner"] = "בעלים",
            ["Manager"] = "מנהל/ת",
            ["Receptionist"] = "קבלה",
            ["Staff"] = "צוות",
        },
    };

    public static EmailText Russian { get; } = new()
    {
        Culture = CultureInfo.GetCultureInfo("ru-RU"),
        Hi = "Здравствуйте, {0}!",
        ReceiptSubject = "Ваш чек {0} от {1}",
        ReceiptBody = "Спасибо за визит. Чек {0} на сумму {1} во вложении.",
        ResetSubject = "Сброс пароля в {0}",
        ResetBody = "Кто-то запросил сброс пароля для вашей учётной записи в {0}. Если это были вы, выберите новый пароль:",
        ResetButton = "Выбрать новый пароль",
        ResetNote = "Ссылка действует 1 день. Если вы этого не запрашивали, просто проигнорируйте письмо: пароль не изменится.",
        InviteSubject = "Приглашение в {0}",
        InviteBody = "{0} приглашает вас в систему управления {1} с ролью «{2}».",
        InviteButton = "Принять приглашение",
        InviteNote = "Ссылка действует 3 дня.",
        ConfirmSubject = "Подтвердите email для {0}",
        ConfirmBody = "Добро пожаловать в {0}! Подтвердите адрес email, чтобы завершить регистрацию и записываться онлайн:",
        ConfirmButton = "Подтвердить email",
        ConfirmNote = "Ссылка действует 3 дня. Если вы не регистрировались, просто проигнорируйте письмо.",
        ExistsSubject = "У вас уже есть учётная запись в {0}",
        ExistsBody = "Кто-то попытался создать учётную запись в {0} с этим адресом email, но она у вас уже есть.",
        SignIn = "Войти",
        ForgotPassword = "Забыли пароль?",
        ResetItHere = "Сбросить его здесь",
        ExistsNote = "Если это были не вы, просто проигнорируйте письмо.",
        BookedIntro = "Вы записаны. До встречи!",
        RequestedIntro = "Мы получили вашу заявку на запись. Мы напишем вам, как только салон её подтвердит.",
        BookedSubject = "Вы записаны: {0}, {1}",
        RequestedSubject = "Заявка на запись: {0}",
        ConfirmedIntro = "Хорошие новости: салон подтвердил вашу запись.",
        DeclinedIntro = "К сожалению, салон не может принять вашу заявку. Пожалуйста, выберите другое время.",
        DeclinedReasonIntro = "К сожалению, салон не может принять вашу заявку: {0} Пожалуйста, выберите другое время.",
        ConfirmedSubject = "Запись подтверждена: {0}, {1}",
        DeclinedSubject = "Запись не подтверждена: {0}",
        BookAnotherTime = "Выбрать другое время",
        ReminderSubject = "Напоминание: {0}, {1}",
        ReminderIntro = "Напоминаем о вашей записи на завтра:",
        ReminderCancel = "Не получается прийти? Сообщите нам, пожалуйста, чтобы время досталось кому-то другому.",
        MyAppointments = "Мои записи",
        ManageAppointments = "Управление записями",
        Service = "Услуга",
        When = "Когда",
        With = "Мастер",
        Price = "Цена",
        Roles = new Dictionary<string, string>
        {
            ["Owner"] = "Владелец",
            ["Manager"] = "Менеджер",
            ["Receptionist"] = "Администратор",
            ["Staff"] = "Мастер",
        },
    };

    public string F(string template, params object?[] args) => string.Format(Culture, template, args);

    public string Role(string role) => Roles.TryGetValue(role, out var name) ? name : role;

    /// <summary>"Tuesday 5 May 2026, 14:00" in the email's language (Russian uses the genitive month: "5 мая").</summary>
    public string Date(DateTimeOffset localStart) => localStart.ToString("dddd d MMMM yyyy, HH:mm", Culture);

    public static string Money(decimal amount, string currency) => $"{amount.ToString("N2", CultureInfo.InvariantCulture)} {currency}";
}
