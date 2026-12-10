using Microsoft.EntityFrameworkCore;
using RealEstateCRM.Helpers;
using RealEstateCRM.Models;

namespace RealEstateCRM.DATA
{
    public static class DatabaseInitializerExtensions
    {
        public static async Task InitializeDatabaseAsync(this IHost host)
        {
            using var scope = host.Services.CreateScope();
            await scope.ServiceProvider.InitializeDatabaseAsync();
        }

        public static async Task InitializeDatabaseAsync(this IServiceProvider serviceProvider)
        {
            var logger = serviceProvider.GetRequiredService<ILogger<RealEstateDbContext>>();
            try
            {
                var db = serviceProvider.GetRequiredService<RealEstateDbContext>();
                logger.LogInformation("[RealEstateCRM] Initializing PostgreSQL database...");

                // 1. Apply idempotent DDL schema (all tables, columns, indexes guarded with IF NOT EXISTS)
                await EnsureIdempotentSchemaAsync(db, logger);

                // 2. Seed RBAC roles & permissions
                await RbacSeed.EnsureAsync(db, logger);

                // 3. Seed default admin user, agency profile, master lookups, and webhook sources
                await EnsureSeedDataAsync(db, logger);

                logger.LogInformation("[RealEstateCRM] Database initialization complete.");
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "[RealEstateCRM] Database initialization failed.");
                throw;
            }
        }

        private static async Task EnsureIdempotentSchemaAsync(RealEstateDbContext db, ILogger logger)
        {
            const string ddl = @"
                CREATE TABLE IF NOT EXISTS ""DataProtectionKeys"" (
                    ""Id"" SERIAL PRIMARY KEY,
                    ""FriendlyName"" TEXT NULL,
                    ""Xml"" TEXT NULL
                );

                CREATE TABLE IF NOT EXISTS crm_roles (
                    id INTEGER GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                    name VARCHAR(128) NOT NULL,
                    description TEXT NOT NULL DEFAULT '',
                    is_active BOOLEAN NOT NULL DEFAULT TRUE,
                    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    last_modified TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    created_by INTEGER NULL,
                    updated_by INTEGER NULL
                );
                CREATE UNIQUE INDEX IF NOT EXISTS ""IX_crm_roles_name"" ON crm_roles (name);

                CREATE TABLE IF NOT EXISTS crm_permissions (
                    id INTEGER GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                    module VARCHAR(64) NOT NULL,
                    action VARCHAR(64) NOT NULL,
                    description TEXT NOT NULL DEFAULT '',
                    code VARCHAR(128) NOT NULL,
                    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP
                );
                CREATE UNIQUE INDEX IF NOT EXISTS ""IX_crm_permissions_code"" ON crm_permissions (code);

                CREATE TABLE IF NOT EXISTS crm_role_permissions (
                    role_id INTEGER NOT NULL REFERENCES crm_roles(id) ON DELETE CASCADE,
                    permission_id INTEGER NOT NULL REFERENCES crm_permissions(id) ON DELETE CASCADE,
                    access_scope INTEGER NOT NULL DEFAULT 0,
                    PRIMARY KEY (role_id, permission_id)
                );

                CREATE TABLE IF NOT EXISTS users (
                    id INTEGER GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                    full_name VARCHAR(256) NOT NULL DEFAULT '',
                    email VARCHAR(256) NOT NULL,
                    phone VARCHAR(64) NOT NULL DEFAULT '',
                    password_hash VARCHAR(256) NOT NULL,
                    role_id INTEGER NULL REFERENCES crm_roles(id) ON DELETE SET NULL,
                    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    is_active BOOLEAN NOT NULL DEFAULT TRUE,
                    is_online BOOLEAN NOT NULL DEFAULT FALSE,
                    last_active_at TIMESTAMPTZ NULL,
                    first_login_at TIMESTAMPTZ NULL,
                    created_by INTEGER NULL,
                    updated_by INTEGER NULL
                );
                CREATE UNIQUE INDEX IF NOT EXISTS ""IX_users_email"" ON users (email);
                CREATE INDEX IF NOT EXISTS ""IX_users_role_id"" ON users (role_id);

                CREATE TABLE IF NOT EXISTS company_profiles (
                    id INTEGER PRIMARY KEY DEFAULT 1,
                    brand_name VARCHAR(128) NOT NULL DEFAULT '',
                    company_name VARCHAR(512) NOT NULL DEFAULT '',
                    tagline VARCHAR(512) NOT NULL DEFAULT '',
                    rera_reg_no VARCHAR(128) NOT NULL DEFAULT '',
                    gstin VARCHAR(32) NOT NULL DEFAULT '',
                    logo_content_type VARCHAR(64) NOT NULL DEFAULT '',
                    logo_base64 TEXT NOT NULL DEFAULT '',
                    favicon_content_type VARCHAR(64) NOT NULL DEFAULT '',
                    favicon_base64 TEXT NOT NULL DEFAULT '',
                    address TEXT NOT NULL DEFAULT '',
                    contact_number VARCHAR(64) NOT NULL DEFAULT '',
                    email VARCHAR(512) NOT NULL DEFAULT '',
                    website VARCHAR(256) NOT NULL DEFAULT '',
                    bank_name VARCHAR(256) NOT NULL DEFAULT '',
                    account_number VARCHAR(64) NOT NULL DEFAULT '',
                    ifsc_code VARCHAR(32) NOT NULL DEFAULT '',
                    branch_name VARCHAR(256) NOT NULL DEFAULT '',
                    signatory_name VARCHAR(256) NOT NULL DEFAULT '',
                    signatory_mobile VARCHAR(64) NOT NULL DEFAULT '',
                    jurisdiction VARCHAR(256) NOT NULL DEFAULT '',
                    terms_conditions_json TEXT NOT NULL DEFAULT '[]',
                    updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP
                );
                ALTER TABLE company_profiles ADD COLUMN IF NOT EXISTS rera_reg_no VARCHAR(128) NOT NULL DEFAULT '';

                CREATE TABLE IF NOT EXISTS localities (
                    id INTEGER GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                    name VARCHAR(150) NOT NULL,
                    city VARCHAR(100) NOT NULL DEFAULT '',
                    state VARCHAR(100) NOT NULL DEFAULT '',
                    pincode VARCHAR(16) NOT NULL DEFAULT '',
                    is_active BOOLEAN NOT NULL DEFAULT TRUE,
                    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    last_modified TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    created_by INTEGER NULL,
                    updated_by INTEGER NULL
                );
                CREATE UNIQUE INDEX IF NOT EXISTS ""IX_localities_name_city"" ON localities (name, city);

                CREATE TABLE IF NOT EXISTS lead_sources (
                    id INTEGER GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                    name VARCHAR(100) NOT NULL,
                    is_active BOOLEAN NOT NULL DEFAULT TRUE,
                    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    last_modified TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    created_by INTEGER NULL,
                    updated_by INTEGER NULL
                );
                CREATE UNIQUE INDEX IF NOT EXISTS ""IX_lead_sources_name"" ON lead_sources (name);

                CREATE TABLE IF NOT EXISTS lead_statuses (
                    id INTEGER GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                    name VARCHAR(100) NOT NULL,
                    sort_order INTEGER NOT NULL DEFAULT 0,
                    is_positive BOOLEAN NOT NULL DEFAULT FALSE,
                    is_conversion_status BOOLEAN NOT NULL DEFAULT FALSE,
                    is_active BOOLEAN NOT NULL DEFAULT TRUE,
                    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    last_modified TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    created_by INTEGER NULL,
                    updated_by INTEGER NULL
                );
                CREATE UNIQUE INDEX IF NOT EXISTS ""IX_lead_statuses_name"" ON lead_statuses (name);

                CREATE TABLE IF NOT EXISTS contacts (
                    id INTEGER GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                    contact_type VARCHAR(40) NOT NULL DEFAULT 'Buyer',
                    salutation VARCHAR(20) NOT NULL DEFAULT '',
                    first_name VARCHAR(128) NOT NULL DEFAULT '',
                    last_name VARCHAR(128) NOT NULL DEFAULT '',
                    mobile VARCHAR(32) NOT NULL DEFAULT '',
                    alternate_mobile VARCHAR(32) NOT NULL DEFAULT '',
                    email VARCHAR(256) NOT NULL DEFAULT '',
                    city VARCHAR(100) NOT NULL DEFAULT '',
                    locality VARCHAR(150) NOT NULL DEFAULT '',
                    address TEXT NOT NULL DEFAULT '',
                    pan_number VARCHAR(20) NOT NULL DEFAULT '',
                    rera_broker_id VARCHAR(64) NOT NULL DEFAULT '',
                    notes TEXT NOT NULL DEFAULT '',
                    owner_user_id INTEGER NULL REFERENCES users(id) ON DELETE SET NULL,
                    is_active BOOLEAN NOT NULL DEFAULT TRUE,
                    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    created_by INTEGER NULL,
                    updated_by INTEGER NULL
                );
                CREATE INDEX IF NOT EXISTS ""IX_contacts_contact_type"" ON contacts (contact_type);

                CREATE TABLE IF NOT EXISTS properties (
                    id INTEGER GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                    property_code VARCHAR(32) NOT NULL,
                    title VARCHAR(256) NOT NULL,
                    project_name VARCHAR(200) NOT NULL DEFAULT '',
                    property_type VARCHAR(32) NOT NULL DEFAULT 'Flat',
                    transaction_type VARCHAR(16) NOT NULL DEFAULT 'Buy',
                    locality VARCHAR(150) NOT NULL DEFAULT '',
                    city VARCHAR(100) NOT NULL DEFAULT '',
                    pincode VARCHAR(16) NOT NULL DEFAULT '',
                    address TEXT NOT NULL DEFAULT '',
                    rera_number VARCHAR(64) NOT NULL DEFAULT '',
                    carpet_area_sqft NUMERIC(12,2) NULL,
                    builtup_area_sqft NUMERIC(12,2) NULL,
                    plot_area_sqft NUMERIC(12,2) NULL,
                    bhk_config VARCHAR(32) NOT NULL DEFAULT '',
                    asking_price NUMERIC(18,2) NOT NULL DEFAULT 0,
                    price_per_sqft NUMERIC(14,2) NULL,
                    is_negotiable BOOLEAN NOT NULL DEFAULT TRUE,
                    owner_contact_id INTEGER NULL REFERENCES contacts(id) ON DELETE SET NULL,
                    status VARCHAR(24) NOT NULL DEFAULT 'Available',
                    assigned_agent_id INTEGER NULL REFERENCES users(id) ON DELETE SET NULL,
                    description TEXT NOT NULL DEFAULT '',
                    facing VARCHAR(32) NOT NULL DEFAULT '',
                    floor_number VARCHAR(32) NOT NULL DEFAULT '',
                    possession_status VARCHAR(64) NOT NULL DEFAULT '',
                    is_active BOOLEAN NOT NULL DEFAULT TRUE,
                    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    created_by INTEGER NULL,
                    updated_by INTEGER NULL
                );
                CREATE UNIQUE INDEX IF NOT EXISTS ""IX_properties_property_code"" ON properties (property_code);
                CREATE INDEX IF NOT EXISTS ""IX_properties_filter"" ON properties (status, property_type, transaction_type, city);

                CREATE TABLE IF NOT EXISTS property_media (
                    id INTEGER GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                    property_id INTEGER NOT NULL REFERENCES properties(id) ON DELETE CASCADE,
                    media_type VARCHAR(32) NOT NULL DEFAULT 'Image',
                    title VARCHAR(160) NOT NULL DEFAULT '',
                    url TEXT NOT NULL DEFAULT '',
                    is_primary BOOLEAN NOT NULL DEFAULT FALSE,
                    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP
                );
                CREATE INDEX IF NOT EXISTS ""IX_property_media_property_id"" ON property_media (property_id);

                CREATE TABLE IF NOT EXISTS leads (
                    id INTEGER GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                    first_name VARCHAR(128) NOT NULL DEFAULT '',
                    last_name VARCHAR(128) NOT NULL DEFAULT '',
                    mobile VARCHAR(32) NOT NULL DEFAULT '',
                    email VARCHAR(256) NOT NULL DEFAULT '',
                    looking_for VARCHAR(16) NOT NULL DEFAULT 'Buy',
                    preferred_property_type VARCHAR(40) NOT NULL DEFAULT '',
                    preferred_locations VARCHAR(512) NOT NULL DEFAULT '',
                    budget_min NUMERIC(18,2) NULL,
                    budget_max NUMERIC(18,2) NULL,
                    preferred_bhk VARCHAR(32) NOT NULL DEFAULT '',
                    lead_source VARCHAR(40) NOT NULL DEFAULT 'Manual',
                    campaign_name VARCHAR(200) NOT NULL DEFAULT '',
                    status VARCHAR(40) NOT NULL DEFAULT 'New',
                    lost_reason VARCHAR(512) NOT NULL DEFAULT '',
                    lead_owner_id INTEGER NULL REFERENCES users(id) ON DELETE SET NULL,
                    next_followup_at TIMESTAMPTZ NULL,
                    notes TEXT NOT NULL DEFAULT '',
                    external_lead_id VARCHAR(128) NOT NULL DEFAULT '',
                    is_active BOOLEAN NOT NULL DEFAULT TRUE,
                    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    created_by INTEGER NULL,
                    updated_by INTEGER NULL
                );
                CREATE INDEX IF NOT EXISTS ""IX_leads_active_status_owner"" ON leads (is_active, status, lead_owner_id);

                ALTER TABLE leads
                    ADD COLUMN IF NOT EXISTS external_lead_id VARCHAR(128) NOT NULL DEFAULT '',
                    ADD COLUMN IF NOT EXISTS platform VARCHAR(32) NOT NULL DEFAULT '',
                    ADD COLUMN IF NOT EXISTS ad_id VARCHAR(128) NOT NULL DEFAULT '',
                    ADD COLUMN IF NOT EXISTS ad_name VARCHAR(256) NOT NULL DEFAULT '',
                    ADD COLUMN IF NOT EXISTS adset_id VARCHAR(128) NOT NULL DEFAULT '',
                    ADD COLUMN IF NOT EXISTS adset_name VARCHAR(256) NOT NULL DEFAULT '',
                    ADD COLUMN IF NOT EXISTS form_id VARCHAR(128) NOT NULL DEFAULT '',
                    ADD COLUMN IF NOT EXISTS form_name VARCHAR(256) NOT NULL DEFAULT '',
                    ADD COLUMN IF NOT EXISTS matched_property_id INTEGER NULL REFERENCES properties(id) ON DELETE SET NULL,
                    ADD COLUMN IF NOT EXISTS raw_form_answers_json JSONB NOT NULL DEFAULT jsonb_build_object(),
                    ADD COLUMN IF NOT EXISTS purchase_timeline VARCHAR(64) NOT NULL DEFAULT '',
                    ADD COLUMN IF NOT EXISTS buyer_purpose VARCHAR(40) NOT NULL DEFAULT '',
                    ADD COLUMN IF NOT EXISTS financing_type VARCHAR(40) NOT NULL DEFAULT '',
                    ADD COLUMN IF NOT EXISTS preferred_visit_slot VARCHAR(40) NOT NULL DEFAULT '',
                    ADD COLUMN IF NOT EXISTS wa_id VARCHAR(32) NOT NULL DEFAULT '',
                    ADD COLUMN IF NOT EXISTS wa_profile_name VARCHAR(160) NOT NULL DEFAULT '',
                    ADD COLUMN IF NOT EXISTS referral_source_url TEXT NOT NULL DEFAULT '',
                    ADD COLUMN IF NOT EXISTS referral_headline VARCHAR(512) NOT NULL DEFAULT '',
                    ADD COLUMN IF NOT EXISTS free_reply_window_expires_at TIMESTAMPTZ NULL;

                CREATE INDEX IF NOT EXISTS ""IX_leads_external_lead_id"" ON leads (external_lead_id) WHERE external_lead_id <> '';
                CREATE INDEX IF NOT EXISTS ""IX_leads_wa_id"" ON leads (wa_id) WHERE wa_id <> '';

                CREATE TABLE IF NOT EXISTS whatsapp_messages (
                    id INTEGER GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                    lead_id INTEGER NOT NULL REFERENCES leads(id) ON DELETE CASCADE,
                    wa_message_id VARCHAR(160) NULL,
                    direction VARCHAR(16) NOT NULL DEFAULT 'Inbound',
                    message_type VARCHAR(24) NOT NULL DEFAULT 'text',
                    body TEXT NOT NULL DEFAULT '',
                    media_url TEXT NOT NULL DEFAULT '',
                    delivery_status VARCHAR(24) NOT NULL DEFAULT 'Received',
                    sent_by_user_id INTEGER NULL REFERENCES users(id) ON DELETE SET NULL,
                    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP
                );
                CREATE UNIQUE INDEX IF NOT EXISTS ""IX_whatsapp_messages_wa_message_id"" ON whatsapp_messages (wa_message_id) WHERE wa_message_id IS NOT NULL;
                CREATE INDEX IF NOT EXISTS ""IX_whatsapp_messages_lead_created"" ON whatsapp_messages (lead_id, created_at ASC);

                CREATE TABLE IF NOT EXISTS lead_histories (
                    id INTEGER GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                    lead_id INTEGER NOT NULL,
                    archived_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    first_name VARCHAR(128) NOT NULL DEFAULT '',
                    last_name VARCHAR(128) NOT NULL DEFAULT '',
                    mobile VARCHAR(32) NOT NULL DEFAULT '',
                    email VARCHAR(256) NOT NULL DEFAULT '',
                    status VARCHAR(40) NOT NULL DEFAULT '',
                    lead_owner_id INTEGER NULL,
                    lost_reason VARCHAR(512) NOT NULL DEFAULT '',
                    created_by INTEGER NULL,
                    updated_by INTEGER NULL
                );
                CREATE INDEX IF NOT EXISTS ""IX_lead_histories_lead_id"" ON lead_histories (lead_id);

                CREATE TABLE IF NOT EXISTS lead_activities (
                    id INTEGER GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                    lead_id INTEGER NOT NULL,
                    activity_type VARCHAR(48) NOT NULL DEFAULT '',
                    message TEXT NOT NULL DEFAULT '',
                    actor_user_id INTEGER NULL,
                    actor_name VARCHAR(160) NOT NULL DEFAULT '',
                    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP
                );
                CREATE INDEX IF NOT EXISTS ""IX_lead_activities_lead_id"" ON lead_activities (lead_id, created_at DESC);

                CREATE TABLE IF NOT EXISTS activity_logs (
                    id INTEGER GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                    entity_type VARCHAR(48) NOT NULL DEFAULT '',
                    entity_id INTEGER NOT NULL DEFAULT 0,
                    action_type VARCHAR(48) NOT NULL DEFAULT '',
                    actor_user_id INTEGER NULL,
                    actor_name VARCHAR(160) NOT NULL DEFAULT '',
                    field_name VARCHAR(64) NULL,
                    old_value TEXT NULL,
                    new_value TEXT NULL,
                    related_record_type VARCHAR(48) NULL,
                    related_record_id INTEGER NULL,
                    message TEXT NOT NULL DEFAULT '',
                    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP
                );
                CREATE INDEX IF NOT EXISTS ""IX_activity_logs_entity"" ON activity_logs (entity_type, entity_id, created_at DESC);

                CREATE TABLE IF NOT EXISTS lead_sync_sources (
                    id INTEGER GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                    code VARCHAR(32) NOT NULL,
                    name VARCHAR(100) NOT NULL,
                    marker_name VARCHAR(64) NOT NULL,
                    is_active BOOLEAN NOT NULL DEFAULT TRUE
                );
                CREATE UNIQUE INDEX IF NOT EXISTS ""IX_lead_sync_sources_code"" ON lead_sync_sources (code);
                CREATE UNIQUE INDEX IF NOT EXISTS ""IX_lead_sync_sources_marker"" ON lead_sync_sources (marker_name);

                CREATE TABLE IF NOT EXISTS lead_sync_source_configs (
                    source_id INTEGER PRIMARY KEY REFERENCES lead_sync_sources(id) ON DELETE CASCADE,
                    is_enabled BOOLEAN NOT NULL DEFAULT TRUE,
                    webhook_url VARCHAR(512) NOT NULL DEFAULT '',
                    verify_token VARCHAR(128) NOT NULL DEFAULT '',
                    secret_or_api_key VARCHAR(256) NOT NULL DEFAULT '',
                    phone_number_id VARCHAR(64) NOT NULL DEFAULT '',
                    default_campaign_name VARCHAR(160) NOT NULL DEFAULT '',
                    updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP
                );
                ALTER TABLE lead_sync_source_configs ADD COLUMN IF NOT EXISTS phone_number_id VARCHAR(64) NOT NULL DEFAULT '';

                CREATE TABLE IF NOT EXISTS lead_sync_source_assignments (
                    id INTEGER GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                    source_id INTEGER NOT NULL REFERENCES lead_sync_sources(id) ON DELETE CASCADE,
                    user_id INTEGER NOT NULL REFERENCES users(id) ON DELETE CASCADE,
                    sort_order INTEGER NOT NULL DEFAULT 0
                );
                CREATE UNIQUE INDEX IF NOT EXISTS ""IX_lead_sync_source_assignments_src_user"" ON lead_sync_source_assignments (source_id, user_id);

                CREATE TABLE IF NOT EXISTS lead_sync_round_robin_states (
                    source_id INTEGER PRIMARY KEY REFERENCES lead_sync_sources(id) ON DELETE CASCADE,
                    next_index INTEGER NOT NULL DEFAULT 0,
                    updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP
                );

                CREATE TABLE IF NOT EXISTS lead_sync_logs (
                    id INTEGER GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                    source_id INTEGER NOT NULL REFERENCES lead_sync_sources(id) ON DELETE CASCADE,
                    received_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    status VARCHAR(32) NOT NULL DEFAULT 'Success',
                    lead_id INTEGER NULL,
                    assigned_user_id INTEGER NULL,
                    payload_summary TEXT NOT NULL DEFAULT ''
                );

                CREATE TABLE IF NOT EXISTS site_visits (
                    id INTEGER GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                    visit_code VARCHAR(32) NOT NULL,
                    lead_id INTEGER NOT NULL REFERENCES leads(id) ON DELETE CASCADE,
                    property_id INTEGER NOT NULL REFERENCES properties(id) ON DELETE CASCADE,
                    agent_id INTEGER NULL REFERENCES users(id) ON DELETE SET NULL,
                    scheduled_at TIMESTAMPTZ NOT NULL,
                    completed_at TIMESTAMPTZ NULL,
                    pickup_required BOOLEAN NOT NULL DEFAULT FALSE,
                    visit_status VARCHAR(32) NOT NULL DEFAULT 'Scheduled',
                    buyer_interest VARCHAR(24) NOT NULL DEFAULT '',
                    feedback_notes TEXT NOT NULL DEFAULT '',
                    next_followup_at TIMESTAMPTZ NULL,
                    is_active BOOLEAN NOT NULL DEFAULT TRUE,
                    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    created_by INTEGER NULL,
                    updated_by INTEGER NULL
                );
                CREATE UNIQUE INDEX IF NOT EXISTS ""IX_site_visits_visit_code"" ON site_visits (visit_code);
                CREATE INDEX IF NOT EXISTS ""IX_site_visits_schedule_status"" ON site_visits (scheduled_at, visit_status);

                CREATE TABLE IF NOT EXISTS deals (
                    id INTEGER GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                    deal_number VARCHAR(32) NOT NULL,
                    title VARCHAR(256) NOT NULL DEFAULT '',
                    lead_id INTEGER NULL REFERENCES leads(id) ON DELETE SET NULL,
                    buyer_contact_id INTEGER NULL REFERENCES contacts(id) ON DELETE SET NULL,
                    property_id INTEGER NULL REFERENCES properties(id) ON DELETE SET NULL,
                    deal_owner_id INTEGER NULL REFERENCES users(id) ON DELETE SET NULL,
                    agreed_price NUMERIC(18,2) NOT NULL DEFAULT 0,
                    token_amount NUMERIC(18,2) NOT NULL DEFAULT 0,
                    token_paid_at TIMESTAMPTZ NULL,
                    token_payment_mode VARCHAR(48) NOT NULL DEFAULT '',
                    commission_percent NUMERIC(6,2) NOT NULL DEFAULT 2.0,
                    commission_amount NUMERIC(18,2) NOT NULL DEFAULT 0,
                    commission_status VARCHAR(24) NOT NULL DEFAULT 'Pending',
                    status VARCHAR(40) NOT NULL DEFAULT 'Token Paid',
                    lost_reason VARCHAR(512) NOT NULL DEFAULT '',
                    expected_close_date TIMESTAMPTZ NULL,
                    notes TEXT NOT NULL DEFAULT '',
                    is_active BOOLEAN NOT NULL DEFAULT TRUE,
                    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    created_by INTEGER NULL,
                    updated_by INTEGER NULL
                );
                CREATE UNIQUE INDEX IF NOT EXISTS ""IX_deals_deal_number"" ON deals (deal_number);
                CREATE INDEX IF NOT EXISTS ""IX_deals_active_status"" ON deals (is_active, status, deal_owner_id);

                CREATE TABLE IF NOT EXISTS deal_stage_histories (
                    id INTEGER GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                    deal_id INTEGER NOT NULL REFERENCES deals(id) ON DELETE CASCADE,
                    previous_stage VARCHAR(48) NOT NULL DEFAULT '',
                    new_stage VARCHAR(48) NOT NULL DEFAULT '',
                    changed_by_user_id INTEGER NULL,
                    changed_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    comment TEXT NOT NULL DEFAULT ''
                );

                CREATE TABLE IF NOT EXISTS deal_payment_milestones (
                    id INTEGER GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                    deal_id INTEGER NOT NULL REFERENCES deals(id) ON DELETE CASCADE,
                    milestone_title VARCHAR(160) NOT NULL DEFAULT '',
                    due_date TIMESTAMPTZ NULL,
                    amount_due NUMERIC(18,2) NOT NULL DEFAULT 0,
                    amount_paid NUMERIC(18,2) NOT NULL DEFAULT 0,
                    paid_at TIMESTAMPTZ NULL,
                    payment_reference VARCHAR(128) NOT NULL DEFAULT '',
                    status VARCHAR(24) NOT NULL DEFAULT 'Pending',
                    notes TEXT NOT NULL DEFAULT '',
                    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    created_by INTEGER NULL,
                    updated_by INTEGER NULL
                );

                CREATE TABLE IF NOT EXISTS deal_documents (
                    id INTEGER GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                    deal_id INTEGER NOT NULL REFERENCES deals(id) ON DELETE CASCADE,
                    document_type VARCHAR(48) NOT NULL DEFAULT 'KYC ID',
                    title VARCHAR(160) NOT NULL DEFAULT '',
                    is_verified BOOLEAN NOT NULL DEFAULT FALSE,
                    verified_by INTEGER NULL,
                    verified_at TIMESTAMPTZ NULL,
                    file_url TEXT NOT NULL DEFAULT '',
                    notes TEXT NOT NULL DEFAULT '',
                    uploaded_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    created_by INTEGER NULL,
                    updated_by INTEGER NULL
                );

                CREATE TABLE IF NOT EXISTS follow_ups (
                    id INTEGER GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                    title VARCHAR(256) NOT NULL DEFAULT '',
                    description TEXT NOT NULL DEFAULT '',
                    task_type VARCHAR(48) NOT NULL DEFAULT 'Callback',
                    status VARCHAR(32) NOT NULL DEFAULT 'Pending',
                    priority VARCHAR(24) NOT NULL DEFAULT 'Medium',
                    due_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    completed_at TIMESTAMPTZ NULL,
                    assignee_user_id INTEGER NULL REFERENCES users(id) ON DELETE SET NULL,
                    related_lead_id INTEGER NULL REFERENCES leads(id) ON DELETE SET NULL,
                    related_site_visit_id INTEGER NULL REFERENCES site_visits(id) ON DELETE SET NULL,
                    related_deal_id INTEGER NULL REFERENCES deals(id) ON DELETE SET NULL,
                    first_due_alert_sent_at TIMESTAMPTZ NULL,
                    last_repetition_alert_sent_at TIMESTAMPTZ NULL,
                    is_escalated_to_admin BOOLEAN NOT NULL DEFAULT FALSE,
                    escalated_to_admin_at TIMESTAMPTZ NULL,
                    is_active BOOLEAN NOT NULL DEFAULT TRUE,
                    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    created_by INTEGER NULL,
                    updated_by INTEGER NULL
                );
                CREATE INDEX IF NOT EXISTS ""IX_follow_ups_sla"" ON follow_ups (is_active, status, due_at);

                CREATE TABLE IF NOT EXISTS notes (
                    id INTEGER GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                    entity_type VARCHAR(48) NOT NULL DEFAULT '',
                    entity_id INTEGER NOT NULL DEFAULT 0,
                    title VARCHAR(200) NOT NULL DEFAULT '',
                    body TEXT NOT NULL DEFAULT '',
                    author_id INTEGER NULL,
                    is_active BOOLEAN NOT NULL DEFAULT TRUE,
                    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    created_by INTEGER NULL,
                    updated_by INTEGER NULL
                );

                CREATE TABLE IF NOT EXISTS comments (
                    id INTEGER GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                    entity_type VARCHAR(48) NOT NULL DEFAULT '',
                    entity_id INTEGER NOT NULL DEFAULT 0,
                    body TEXT NOT NULL DEFAULT '',
                    author_id INTEGER NULL,
                    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    created_by INTEGER NULL,
                    updated_by INTEGER NULL
                );
            ";

            await db.Database.ExecuteSqlRawAsync(ddl);
            logger.LogInformation("[RealEstateCRM] Idempotent PostgreSQL schema verified.");
        }

        private static async Task EnsureSeedDataAsync(RealEstateDbContext db, ILogger logger)
        {
            // Seed only the default Admin user on first migration; no sample/demo business data.
            var adminRole = await db.Roles.FirstOrDefaultAsync(r => r.Name == "Admin");

            if (!await db.Users.AnyAsync())
            {
                var admin = new User
                {
                    FullName = "Vanik Admin",
                    Email = "admin@realestatecrm.in",
                    Phone = string.Empty,
                    PasswordHash = BCrypt.Net.BCrypt.HashPassword("Admin@123"),
                    RoleId = adminRole?.Id,
                    IsActive = true,
                };
                await db.Users.AddAsync(admin);
                await db.SaveChangesAsync();
                logger.LogInformation("[RealEstateCRM] Seeded default admin user (admin@realestatecrm.in / Admin@123).");
            }
        }
    }
}
