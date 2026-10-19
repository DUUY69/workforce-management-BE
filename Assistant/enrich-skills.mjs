/**
 * Bổ sung examples cho skills — chạy: node BE/Assistant/enrich-skills.mjs
 */
import fs from "fs";
import path from "path";
import { fileURLToPath } from "url";

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const file = path.join(__dirname, "skills.json");
const doc = JSON.parse(fs.readFileSync(file, "utf8"));

const extra = {
  shift_regs_pending_approval: ["ca cho duyet", "bao nhieu ca pending", "duyet ca"],
  shift_regs_by_employee: ["lich ca tuan nay", "oanh tuan nay", "nv nay lam ca nao"],
  shift_regs_by_store_day: ["hom nay ai lam", "ai lam ca hom nay", "q7 hom nay"],
  shift_regs_rejected: ["ca tu choi", "ca bi huy"],
  shift_staffing_summary: ["du nhan su chua", "may nguoi ca hom nay", "nhan su ca"],
  shift_staffing_understaffed: ["thieu nhan su", "ch thieu ca", "chua du nguoi"],
  shift_staffing_overstaffed: ["du nhan su", "thua nguoi ca"],
  shift_my_today: ["ca hom nay cua em", "hom nay em lam gi"],
  shift_my_week: ["lich tuan nay", "tuan nay em lam ca nao"],
  attendance_my_today: ["hom nay em cham chua", "da cham chua", "cham cong hom nay"],
  attendance_late_arrival: ["ai tre", "di tre hom nay", "tre hom nay"],
  attendance_missing_checkin: ["chua check in", "chua vao ca", "ai chua check"],
  attendance_missing_checkout: ["chua checkout", "quen tan ca", "chua ra ca"],
  attendance_absent_confirmed: ["ai vang", "vang hom nay", "nv vang"],
  attendance_early_leave: ["tan som", "ve som"],
  attendance_flagged_records: ["ca bi co", "canh bao sua gio", "ban ghi bi co"],
  attendance_hours_worked: ["tong gio cong", "bao nhieu gio", "gio da cham"],
  attendance_compare_scheduled_vs_actual: ["ca dang ky vs thuc te", "lech gio", "khong dung ca"],
  attendance_pending_review: ["cho xac nhan cham cong", "chua duyet gio"],
  payroll_my_history: ["luong cua em", "luong thang truoc"],
  payroll_detail_employee: ["phieu luong", "luong thang nay"],
  payroll_estimated_month: ["luong du kien", "thang nay duoc bao nhieu"],
  payroll_deduction_insurance: ["tru bao hiem", "khau tru bh"],
  payroll_list_by_store: ["bang luong cua hang", "luong ch"],
  employee_detail: ["ho so nhan vien", "thong tin nv"],
  employee_salary_grade: ["bac luong", "he so luong"],
  employee_primary_store: ["ch chinh", "lam o cua hang nao"],
  employee_insurance_config: ["bao hiem nv", "cau hinh bh"],
  employee_bank_info: ["tai khoan ngan hang", "stk nv"],
  operations_dashboard_kpi: ["tom tat van hanh", "kpi hom nay", "tinh hinh hom nay"],
  operations_dashboard_alerts: ["canh bao hom nay", "co canh bao gi"],
  nav_open_page: ["mo cham cong", "mo phan ca", "mo luong", "mo nhan vien"],
  help_capabilities: ["ban co the lam gi", "ho tro gi", "huong dan"],
  announcements_list: ["thong bao moi", "co thong bao gi"],
  config_shifts_definitions: ["khung ca", "dinh nghia ca"],
  config_salary_grades: ["bac luong he thong", "cau hinh luong"],
  shift_alert_proactive: ["canh bao ca", "co van de ca khong", "ca can chu y"],
  attendance_alert_proactive: ["canh bao cham cong", "cham cong can chu y", "co van de cham cong"],
  attendance_store_alert_level: ["q7 thang nay on khong", "muc canh bao ch", "ch cham cong the nao"],
  attendance_edit_count_high: ["ch sua gio nhieu", "sua gio bat thuong", "ai sua gio nhieu"],
  employee_insurance_self_report: ["bao hiem tu tra", "bc bh tu tra", "chi phi bh tu tra"],
  config_stores_settings: ["cau hinh cua hang", "ch can bao nhieu nguoi", "dang ky ca truoc may ngay"],
  action_run_payroll: ["tinh luong", "chay bang luong", "tinh luong thang nay"],
  camera_stores_active: ["camera ai dang chay", "ch bat camera", "cua hang nao bat camera"],
  camera_recognition_today: ["nhan dien hom nay", "face ai hom nay", "camera hom nay"],
  camera_recognition_history: ["lich su nhan dien", "face log nv"],
  employee_face_status: ["khuon mat nv", "dang ky mat chua", "face registered"],
  employee_face_not_registered: ["chua khuon mat", "ai chua dang ky mat", "nv chua face"],
  employee_work_experience: ["kinh nghiem lam viec", "lam o dau truoc"],
  employee_salary_coefficient_history: ["lich su he so", "he so luong thay doi"],
  config_insurance_rates: ["muc bao hiem he thong", "cau hinh bao hiem"],
  action_approve_shifts: ["duyet het ca cho", "duyet tat ca ca cho"],
};

for (const skill of doc.skills) {
  const add = extra[skill.id];
  if (!add) continue;
  const set = new Set([...(skill.examples || []), ...add]);
  skill.examples = [...set];
}

doc.stats = {
  ...doc.stats,
  total: doc.skills.length,
  implemented: 69,
  examples: doc.skills.reduce((n, s) => n + (s.examples?.length || 0), 0),
};

fs.writeFileSync(file, JSON.stringify(doc, null, 2));
console.log("Examples total:", doc.stats.examples);
