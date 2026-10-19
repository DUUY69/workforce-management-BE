namespace WorkforceManagement.Api.Services;



public static class WfAssistantImplementedHandlers

{

    private static readonly HashSet<string> Handlers = new(StringComparer.OrdinalIgnoreCase)

    {

        "help_capabilities",

        "nav_open_page",

        "attendance_my_today",

        "attendance_late_arrival",

        "attendance_missing_checkin",

        "attendance_missing_checkout",

        "attendance_day_board",

        "attendance_pending_review",

        "attendance_list",

        "attendance_absent_confirmed",

        "attendance_early_leave",

        "attendance_flagged_records",

        "attendance_hours_worked",

        "attendance_compare_scheduled_vs_actual",

        "attendance_open_review",

        "attendance_manual_entry_hint",

        "attendance_store_alerts_month",

        "shift_regs_pending_approval",

        "shift_regs_list",

        "shift_regs_approved_today",

        "shift_regs_by_employee",

        "shift_regs_by_store_day",

        "shift_regs_rejected",

        "shift_my_today",

        "shift_my_week",

        "shift_staffing_understaffed",

        "shift_staffing_overstaffed",

        "shift_staffing_summary",

        "shift_manager_assigned_stores",

        "shift_auto_schedule_hint",

        "shift_registration_horizon",

        "shift_blocks_merged_display",

        "payroll_my_history",

        "payroll_list_by_store",

        "payroll_status",

        "payroll_detail_employee",

        "payroll_deduction_insurance",

        "payroll_estimated_month",

        "payroll_hours_basis",

        "employee_list",

        "employee_detail",

        "employee_salary_grade",

        "employee_primary_store",

        "employee_insurance_config",

        "employee_bank_info",

        "operations_dashboard_kpi",

        "operations_dashboard_alerts",

        "action_approve_shifts",

        "action_review_attendance",

        "announcements_unread",

        "announcements_list",

        "config_shifts_definitions",

        "config_salary_grades",

        "delivery_allowances",

        "shift_alert_proactive",

        "attendance_alert_proactive",

        "attendance_store_alert_level",

        "attendance_edit_count_high",

        "employee_insurance_self_report",

        "config_stores_settings",

        "action_run_payroll",

        "camera_stores_active",

        "camera_recognition_today",

        "camera_recognition_history",

        "employee_face_status",

        "employee_face_not_registered",

        "employee_work_experience",

        "employee_salary_coefficient_history",

        "config_insurance_rates",

    };



    public static bool IsImplemented(string? handlerOrSkillId) =>

        !string.IsNullOrWhiteSpace(handlerOrSkillId) && Handlers.Contains(handlerOrSkillId);



    public static IReadOnlyCollection<string> All => Handlers;

}


