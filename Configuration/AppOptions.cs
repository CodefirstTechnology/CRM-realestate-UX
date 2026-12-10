namespace RealEstateCRM.Configuration
{
    public class DatabaseOptions
    {
        public const string SectionName = "Database";
        public bool AutoMigrateOnStartup { get; set; } = true;
    }

    public class WebhookOptions
    {
        public const string SectionName = "Webhooks";
        public MetaWebhookConfig Meta { get; set; } = new();
        public WhatsAppWebhookConfig WhatsApp { get; set; } = new();
    }

    public class MetaWebhookConfig
    {
        public string VerifyToken { get; set; } = "realestate_meta_verify_token";
        public string AppSecret { get; set; } = string.Empty;
        public bool Enabled { get; set; } = true;
    }

    public class WhatsAppWebhookConfig
    {
        public string VerifyToken { get; set; } = "realestate_whatsapp_verify_token";
        public string ApiKey { get; set; } = string.Empty;
        public bool Enabled { get; set; } = true;
    }
}
