using METANOIA.Application.Interfaces.Repositories;
using METANOIA.Application.Interfaces.Services;
using METANOIA.Infrastructure.Data;
using METANOIA.Infrastructure.Repositories;
using METANOIA.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace METANOIA.Infrastructure
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
        {
            // Mặc định không ghi AdminActionLog; web project thay bằng bản đọc HttpContext
            services.TryAddScoped<IAdminAuditContext, NullAdminAuditContext>();
            services.AddScoped<AdminAuditSaveChangesInterceptor>();
            services.AddDbContext<AppDbContext>((serviceProvider, options) =>
                options.UseNpgsql(configuration.GetConnectionString("DefaultConnection"))
                    .AddInterceptors(serviceProvider.GetRequiredService<AdminAuditSaveChangesInterceptor>()));

            services.AddScoped<IUnitOfWork, UnitOfWork>();
            services.AddSingleton(TimeProvider.System);
            services.Configure<SubscriptionOptions>(configuration.GetSection("Subscription"));
            services.AddScoped<IUserSetupRepository, UserSetupRepository>();
            services.AddScoped<IUserInitializationService, UserInitializationService>();
            services.AddScoped<IMeService, MeService>();
            services.AddScoped<IReviewMemoryService, ReviewMemoryService>();
            services.AddScoped<IAdminUserRepository, AdminUserRepository>();
            services.AddScoped<IAdminUserService, AdminUserService>();
            services.AddScoped<IAiUsageRepository, AiUsageRepository>();
            services.AddScoped<IAiUsageReportService, AiUsageReportService>();
            services.AddScoped<IAdminAuditLogRepository, AdminAuditLogRepository>();
            services.AddScoped<IAdminAuditLogService, AdminAuditLogService>();
            services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
            services.AddSingleton<GoogleSyncGate>();
            services.AddScoped<IGoogleCalendarWebhookService, GoogleCalendarWebhookService>();
            services.AddScoped<ICalendarRepository, CalendarRepository>();
            services.AddScoped<ICalendarService, CalendarViewService>();
            services.AddScoped<IUserRepository, AuthRepository>();
            services.AddScoped<IUserService, AuthService>();
            services.AddScoped<IGoogleTokenValidator, GoogleTokenValidator>();
            services.AddScoped<IJwtTokenGenerator, JwtTokenGenerator>();
            services.AddScoped<IGoogleConnectionRepository, GoogleConnectionRepository>();
            services.AddScoped<IGoogleCalendarConnectionService, GoogleCalendarConnectionService>();
            services.AddScoped<GoogleCalendarClientProvider>();
            services.AddScoped<IGoogleCalendarEventRepository, GoogleCalendarEventRepository>();
            services.AddScoped<IGoogleCalendarEventService, GoogleCalendarEventService>();
            services.AddScoped<IGoogleCalendarSyncService, GoogleCalendarSyncService>();
            services.AddScoped<GoogleOAuthClient>();
            services.AddScoped<IProjectRepository, ProjectRepository>();
            services.AddScoped<IProjectArchiveGuard, ProjectArchiveGuard>();
            services.AddScoped<IProjectService, ProjectService>();
            services.AddScoped<IClientRepository, ClientRepository>();
            services.AddScoped<IClientService, ClientService>();
            services.AddScoped<IDomainRepository, DomainRepository>();
            services.AddScoped<IDomainService, DomainService>();
            services.AddScoped<IMilestoneRepository, MilestoneRepository>();
            services.AddScoped<IMilestoneService, MilestoneService>();
            services.AddScoped<ITaskRepository, TaskRepository>();
            services.AddScoped<ITaskService, TaskService>();
            services.AddScoped<ISubTaskRepository, SubTaskRepository>();
            services.AddScoped<ISubTaskService, SubTaskService>();
            services.AddScoped<IScheduleSlotRepository, ScheduleSlotRepository>();
            services.AddScoped<IScheduleSlotService, ScheduleSlotService>();
            services.AddScoped<IScheduleChangeLogRepository, ScheduleChangeLogRepository>();
            services.AddScoped<IScheduleChangeLogService, ScheduleChangeLogService>();
            services.AddScoped<IProjectDocumentRepository, ProjectDocumentRepository>();
            services.AddScoped<IProjectDocumentService, ProjectDocumentService>();
            services.AddScoped<IFileStorage, LocalFileStorage>();
            services.AddScoped<ISubscriptionPlanRepository, SubscriptionPlanRepository>();
            services.AddScoped<ISubscriptionPlanService, SubscriptionPlanService>();
            services.AddScoped<IUserSubscriptionRepository, UserSubscriptionRepository>();
            services.AddScoped<IUserSubscriptionService, UserSubscriptionService>();
            services.AddScoped<IPaymentTransactionRepository, PaymentTransactionRepository>();
            services.AddScoped<IPaymentTransactionService, PaymentTransactionService>();
            services.AddScoped<IPaymentService, PaymentService>();
            services.Configure<PayOSOptions>(configuration.GetSection("PayOS"));
            services.Configure<PaymentOptions>(configuration.GetSection("Payments"));
            services.AddHttpClient<IPayOSClient, PayOSClient>(client => client.Timeout = TimeSpan.FromSeconds(15));
            services.AddHostedService<PaymentReconciliationWorker>();
            services.AddScoped<IInvoiceRepository, InvoiceRepository>();
            services.AddScoped<IInvoiceService, InvoiceService>();
            services.Configure<AiServiceOptions>(configuration.GetSection("AiService"));
            services.AddHttpClient<IAiServiceClient, AiServiceClient>();
            services.AddScoped<IScheduleProposalService, ScheduleProposalService>();
            services.AddScoped<IUserPushSubscriptionRepository, UserPushSubscriptionRepository>();
            services.AddScoped<INotificationRepository, NotificationRepository>();
            services.AddScoped<IPushSubscriptionService, PushSubscriptionService>();
            services.AddScoped<INotificationService, NotificationService>();
            services.AddScoped<IFocusSessionRepository, FocusSessionRepository>();
            services.AddScoped<IFocusSessionService, FocusSessionService>();
            services.AddScoped<IScheduleJobService, ScheduleJobService>();
            services.AddScoped<ITaskProgressService, TaskProgressService>();
            services.AddScoped<IStatusResyncService, StatusResyncService>();
            services.AddScoped<IPlanLimitService, PlanLimitService>();
            services.AddScoped<IRevenueRepository, RevenueRepository>();
            services.AddScoped<IRevenueReportService, RevenueReportService>();
            services.AddScoped<SlotBackgroundJobs>();

            // Nhánh Group (làm việc nhóm), docs/GROUP_FEATURE.md
            services.AddScoped<IGroupRepository, GroupRepository>();
            services.AddScoped<IGroupWorkRepository, GroupWorkRepository>();
            services.AddScoped<IGroupAccessService, GroupAccessService>();
            services.AddScoped<IGroupNotifier, GroupNotifier>();
            services.AddScoped<IGroupService, GroupService>();
            services.AddScoped<IGroupInvitationService, GroupInvitationService>();
            services.AddScoped<IGroupMilestoneService, GroupMilestoneService>();
            services.AddScoped<IGroupTaskService, GroupTaskService>();
            services.AddScoped<IGroupCommentService, GroupCommentService>();
            services.AddScoped<IGroupProgressService, GroupProgressService>();

            // Admin quản trị nhóm: xem, thống kê, lưu trữ, khôi phục
            services.AddScoped<IAdminGroupRepository, AdminGroupRepository>();
            services.AddScoped<IAdminGroupService, AdminGroupService>();

            // Nhánh Group đợt 2: bấm giờ, kiểm tra lịch người nhận việc, đề xuất đổi giờ
            services.AddScoped<GroupTaskProgress>();
            services.AddScoped<IGroupFocusService, GroupFocusService>();
            services.AddScoped<IGroupAvailabilityService, GroupAvailabilityService>();
            services.AddScoped<IGroupChangeRequestService, GroupChangeRequestService>();

            // Member tự xếp lịch cho việc nhóm (dùng chung ScheduleSlot) và dọn slot khi việc đổi người hoặc thành viên rời nhóm
            services.AddScoped<IGroupScheduleService, GroupScheduleService>();
            services.AddScoped<GroupSlotCleanup>();
            services.AddScoped<GroupArchiveWorkflow>();
            services.AddHttpClient();

            return services;
        }
    }
}
