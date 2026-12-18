document.addEventListener("DOMContentLoaded", () => {
    // 1. Áp dụng theme Sáng/Tối nếu người dùng chủ động bật qua nút trên sidebar
    const savedTheme = localStorage.getItem("vertix_theme_mode");
    if (savedTheme === "dark") {
        document.body.classList.add("theme-dark");
    } else if (savedTheme === "light" && !document.body.dataset.forceDark) {
        document.body.classList.remove("theme-dark");
    }

    // 2. Count-Up Animation
    document.querySelectorAll("[data-countup]").forEach((el) => {
        const target = Number(el.getAttribute("data-countup") || "0");
        const suffix = el.getAttribute("data-suffix") || "";
        const duration = 850;
        const start = performance.now();

        function step(now) {
            const progress = Math.min((now - start) / duration, 1);
            const eased = 1 - Math.pow(1 - progress, 3);
            const current = Math.round(target * eased);
            el.textContent = current.toLocaleString("vi-VN") + suffix;
            if (progress < 1) requestAnimationFrame(step);
        }
        requestAnimationFrame(step);
    });

    // 3. Bar Chart Rise Animation
    requestAnimationFrame(() => {
        document.querySelectorAll("[data-bar-height]").forEach((bar, idx) => {
            setTimeout(() => {
                bar.style.height = bar.getAttribute("data-bar-height") || "20%";
            }, idx * 70);
        });
    });

    // 4. Gemini API Key prefill
    const input = document.getElementById("geminiKeyInput");
    if (input) input.value = localStorage.getItem("vertix_gemini_api_key") || "";

    // 5. Mở sẵn modal chi tiết hội viên nếu có ?memberId=...
    const initMemberEl = document.getElementById("initialMemberData");
    if (initMemberEl) {
        openMemberDetailFromCard(initMemberEl);
    }
});

function toggleGlobalTheme() {
    const isDark = document.body.classList.toggle("theme-dark");
    localStorage.setItem("vertix_theme_mode", isDark ? "dark" : "light");
}

function switchManageTab(tabId, btn) {
    document.querySelectorAll(".manage-pane").forEach((p) => (p.style.display = "none"));
    const target = document.getElementById(tabId);
    if (target) target.style.display = "block";
    document.querySelectorAll(".subtab-btn").forEach((b) => b.classList.remove("active"));
    if (btn) btn.classList.add("active");
}

function switchTierTab(tier, btn) {
    document.querySelectorAll(".tier-pane").forEach((p) => (p.style.display = "none"));
    const target = document.getElementById("tier-" + tier);
    if (target) target.style.display = "block";
    document.querySelectorAll(".tier-tab-btn").forEach((b) => b.classList.remove("active"));
    if (btn) btn.classList.add("active");
}

let currentMemberStatusFilter = "";
let currentMemberSearchQuery = "";
let currentDetailMember = null;

function applyMemberFilters() {
    const q = currentMemberSearchQuery;
    const stFilter = currentMemberStatusFilter.toLowerCase();
    let visibleCount = 0;

    document.querySelectorAll("#tblMembers tbody tr").forEach((row) => {
        const st = (row.getAttribute("data-status") || "").toLowerCase();
        const matchesStatus = !stFilter || st === stFilter;
        const matchesQuery = !q || row.innerText.toLowerCase().includes(q);
        row.style.display = (matchesStatus && matchesQuery) ? "" : "none";
    });

    document.querySelectorAll("#membersVisualGrid .member-grid-card").forEach((card) => {
        const st = (card.getAttribute("data-status") || "").toLowerCase();
        const searchBlob = (card.getAttribute("data-search") || card.innerText || "").toLowerCase();
        const matchesStatus = !stFilter || st === stFilter;
        const matchesQuery = !q || searchBlob.includes(q);
        const show = matchesStatus && matchesQuery;
        card.style.display = show ? "flex" : "none";
        if (show) visibleCount++;
    });

    const emptyBanner = document.getElementById("memberFilterEmpty");
    if (emptyBanner) {
        emptyBanner.style.display = visibleCount === 0 ? "block" : "none";
    }
}

function filterMemberRows(query) {
    currentMemberSearchQuery = (query || "").toLowerCase().trim();
    applyMemberFilters();
}

function filterMembersByStatus(status, btn) {
    document.querySelectorAll(".status-filter-btn").forEach((b) => b.classList.remove("active"));
    if (btn) btn.classList.add("active");
    currentMemberStatusFilter = (status || "").trim();
    applyMemberFilters();
}

function openMemberDetailModal(hv, photoUrl) {
    if (!hv) return;
    currentDetailMember = hv;

    const setText = (id, val) => {
        const el = document.getElementById(id);
        if (el) el.textContent = val;
    };

    setText("detailModalTitle", hv.hoTen || "Hội viên");
    setText("detailModalSubtitle", `${hv.maThe || ""} • ${hv.gioiTinh || "Hội viên"} • ${hv.sdt || "Chưa có SĐT"}`);
    setText("detailCardCode", hv.maThe || "");
    setText("detailCardHolder", hv.hoTen || "");
    setText("detailCardExp", hv.ngayHetHanText || "");
    setText("detailCardPoints", `${Number(hv.diemTichLuy || 0).toLocaleString("vi-VN")} pts`);

    const tierBadge = document.getElementById("detailCardTier");
    if (tierBadge) {
        const tier = hv.hangThanhVien || "Silver";
        tierBadge.textContent = tier;
        tierBadge.className = "badge-pill " + (tier === "Platinum" ? "badge-navy" : tier === "Gold" ? "badge-gold" : "badge-warn");
    }

    const statusBadge = document.getElementById("detailStatusBadge");
    if (statusBadge) {
        const st = hv.trangThai || "Hoạt động";
        statusBadge.textContent = st;
        statusBadge.className = "badge-pill " + (st === "Hoạt động" ? "badge-ok" : st === "Sắp hết hạn" ? "badge-warn" : "badge-danger");
    }

    const coverImg = document.getElementById("detailCoverImg");
    if (coverImg && photoUrl) coverImg.src = photoUrl;

    setText("detailStatPkg", hv.tenGoi || "Chưa đăng ký");
    setText("detailStatPt", hv.tenHlv || "Tự tập linh hoạt");
    setText("detailStatSessions", `${hv.soBuoi30Ngay || 0} buổi / 30 ngày`);
    setText("detailStatTenure", `${hv.thamNienThang || 0} tháng • ${hv.email || "Chưa có email"}`);

    const rewardsLink = document.getElementById("detailRewardsLink");
    if (rewardsLink) rewardsLink.href = `/Home/Program?hvId=${hv.maHv}`;

    const checkInInput = document.getElementById("detailCheckInMaHv");
    if (checkInInput) checkInInput.value = hv.maHv;

    const renewInput = document.getElementById("detailRenewMaHv");
    if (renewInput) renewInput.value = hv.maHv;

    const renewPkgSelect = document.getElementById("detailRenewMaGoi");
    if (renewPkgSelect && hv.maGoiHienTai) renewPkgSelect.value = hv.maGoiHienTai;

    const deleteInput = document.getElementById("detailDeleteMaHv");
    if (deleteInput) deleteInput.value = hv.maHv;

    const deleteForm = document.getElementById("detailDeleteForm");
    if (deleteForm) {
        deleteForm.onsubmit = function () {
            return confirm(`Xóa hội viên ${hv.hoTen || ""}?`);
        };
    }

    openModal("modalMemberDetail");
}

function editCurrentDetailMember() {
    if (!currentDetailMember) return;
    closeModal("modalMemberDetail");
    openEditMemberModal(currentDetailMember);
}

function openMemberDetailFromCard(el) {
    if (!el) return;
    const raw = el.getAttribute("data-member");
    const photo = el.getAttribute("data-photo") || "";
    if (!raw) return;
    try {
        const hv = JSON.parse(raw);
        openMemberDetailModal(hv, photo);
    } catch (e) {
        console.error("Không đọc được dữ liệu hội viên:", e);
    }
}

let currentRiskFilter = "";
let currentRiskQuery = "";

function applyAnalyticsFilters() {
    const q = currentRiskQuery;
    const rFilter = currentRiskFilter.toLowerCase();
    let visibleCount = 0;

    document.querySelectorAll("#analyticsVisualGrid .member-grid-card").forEach((card) => {
        const risk = (card.getAttribute("data-risk") || "").toLowerCase();
        const searchBlob = (card.getAttribute("data-search") || card.innerText || "").toLowerCase();
        const matchesRisk = !rFilter || risk === rFilter;
        const matchesQuery = !q || searchBlob.includes(q);
        const show = matchesRisk && matchesQuery;
        card.style.display = show ? "flex" : "none";
        if (show) visibleCount++;
    });

    const emptyBanner = document.getElementById("analyticsFilterEmpty");
    if (emptyBanner) {
        emptyBanner.style.display = visibleCount === 0 ? "block" : "none";
    }
}

function filterAnalyticsRows(query) {
    currentRiskQuery = (query || "").toLowerCase().trim();
    applyAnalyticsFilters();
}

function filterAnalyticsByRisk(risk, btn) {
    document.querySelectorAll(".risk-filter-btn").forEach((b) => b.classList.remove("active"));
    if (btn) btn.classList.add("active");
    currentRiskFilter = (risk || "").trim();
    applyAnalyticsFilters();
}

function openMlDetailFromCard(el) {
    if (!el) return;
    const raw = el.getAttribute("data-ml");
    const photo = el.getAttribute("data-photo") || "";
    if (!raw) return;

    try {
        const p = JSON.parse(raw);
        const setText = (id, val) => {
            const node = document.getElementById(id);
            if (node) node.textContent = val;
        };

        const cover = document.getElementById("mlDetailCover");
        if (cover && photo) cover.src = photo;

        setText("mlDetailName", p.hoTen || "Hội viên");
        setText("mlDetailPkg", p.tenGoi || "Gói thành viên Vertix");
        setText("mlDetailSessions", `${p.soBuoi30Ngay ?? 0} buổi`);
        setText("mlDetailAbsent", `${p.soNgayChuaTap ?? 0} ngày`);
        setText("mlDetailRemaining", `${p.ngayConLai ?? 0} ngày`);
        setText("mlDetailProb", `${p.churnProbabilityPercent ?? 0}%`);
        setText("mlDetailRec", p.recommendation || "Theo dõi chuyên cần định kỳ.");

        const badge = document.getElementById("mlDetailRiskBadge");
        if (badge) {
            const lvl = p.riskLevel || "Thấp";
            badge.textContent = `Rủi ro ${lvl} (${p.churnProbabilityPercent ?? 0}%)`;
            badge.className = "badge-pill " + (lvl === "Cao" ? "badge-danger" : lvl === "Trung bình" ? "badge-warn" : "badge-ok");
        }

        const bar = document.getElementById("mlDetailProgressBar");
        if (bar) {
            const pct = Math.min(100, Math.max(5, Number(p.churnProbabilityPercent || 5)));
            bar.style.width = `${pct}%`;
            bar.style.background = p.riskLevel === "Cao" ? "#dc2626" : p.riskLevel === "Trung bình" ? "#d97706" : "#1F6F54";
        }

        const actionLink = document.getElementById("mlDetailActionLink");
        if (actionLink && p.maHv) {
            actionLink.href = `/Home/Members?memberId=${p.maHv}`;
        }

        openModal("modalMlDetail");
    } catch (e) {
        console.error("Không đọc được dữ liệu dự đoán ML:", e);
    }
}

let currentScheduleStatusFilter = "";
let currentScheduleSearchQuery = "";

function applyScheduleFilters() {
    const q = currentScheduleSearchQuery;
    const stFilter = currentScheduleStatusFilter.toLowerCase();
    let visibleCount = 0;

    document.querySelectorAll("#schedulesVisualGrid .member-grid-card").forEach((card) => {
        const st = (card.getAttribute("data-status") || "").toLowerCase();
        const searchBlob = (card.getAttribute("data-search") || card.innerText || "").toLowerCase();
        const matchesStatus = !stFilter || st === stFilter;
        const matchesQuery = !q || searchBlob.includes(q);
        const show = matchesStatus && matchesQuery;
        card.style.display = show ? "flex" : "none";
        if (show) visibleCount++;
    });

    const emptyBanner = document.getElementById("scheduleFilterEmpty");
    if (emptyBanner) {
        emptyBanner.style.display = visibleCount === 0 ? "block" : "none";
    }
}

function filterScheduleRows(query) {
    currentScheduleSearchQuery = (query || "").toLowerCase().trim();
    applyScheduleFilters();
}

function filterSchedulesByStatus(status, btn) {
    document.querySelectorAll(".schedule-filter-btn").forEach((b) => b.classList.remove("active"));
    if (btn) btn.classList.add("active");
    currentScheduleStatusFilter = (status || "").trim();
    applyScheduleFilters();
}

function openScheduleDetailFromCard(el) {
    if (!el) return;
    const raw = el.getAttribute("data-schedule");
    const photo = el.getAttribute("data-photo") || "";
    if (!raw) return;

    try {
        const s = JSON.parse(raw);
        const setText = (id, val) => {
            const node = document.getElementById(id);
            if (node) node.textContent = val;
        };

        const cover = document.getElementById("schedDetailCover");
        if (cover && photo) cover.src = photo;

        setText("schedDetailTitle", s.tieuDe || "Buổi tập Vertix");
        setText("schedDetailTime", s.thoiGian || "-");
        setText("schedDetailTrainer", s.tenHlv || "Chưa gán HLV");
        setText("schedDetailMember", s.tenHoiVien || "Lớp mở GroupX");
        setText("schedDetailRoom", s.phongTap || "-");

        const badge = document.getElementById("schedDetailStatusBadge");
        if (badge) {
            const st = s.trangThai || "Đã đặt lịch";
            badge.textContent = st;
            badge.className = "badge-pill " + (st === "Đang diễn ra" || st === "Hoàn thành" ? "badge-ok" : st === "Đã hủy" ? "badge-danger" : st === "Sắp diễn ra" ? "badge-gold" : "badge-navy");
        }

        const memberBtn = document.getElementById("schedDetailMemberBtn");
        if (memberBtn) {
            if (s.maHv) {
                memberBtn.href = `/Home/Members?memberId=${s.maHv}`;
                memberBtn.style.display = "inline-flex";
            } else {
                memberBtn.style.display = "none";
            }
        }

        const schedStatusMaLich = document.getElementById("schedStatusMaLich");
        if (schedStatusMaLich) schedStatusMaLich.value = s.maLich || "";
        const schedStatusSelect = document.getElementById("schedStatusSelect");
        if (schedStatusSelect && s.trangThai) schedStatusSelect.value = s.trangThai;
        const schedDeleteMaLich = document.getElementById("schedDeleteMaLich");
        if (schedDeleteMaLich) schedDeleteMaLich.value = s.maLich || "";

        openModal("modalScheduleDetail");
    } catch (e) {
        console.error("Không đọc được chi tiết lịch tập:", e);
    }
}

let activeTrainerDetail = null;

function openTrainerDetailFromCard(el) {
    if (!el) return;
    const raw = el.getAttribute("data-trainer");
    const photo = el.getAttribute("data-photo") || "";
    if (!raw) return;

    try {
        const t = JSON.parse(raw);
        activeTrainerDetail = t;
        const setText = (id, val) => {
            const node = document.getElementById(id);
            if (node) node.textContent = val;
        };

        const cover = document.getElementById("trainerDetailCover");
        if (cover && photo) cover.src = photo;

        setText("trainerDetailName", t.hoTen || "Huấn luyện viên");
        setText("trainerDetailSpec", t.chuyenMon || "");
        setText("trainerDetailStatus", t.trangThai || "Đang dạy");
        setText("trainerDetailExp", `${t.kinhNghiemNam ?? 0} năm kinh nghiệm`);
        setText("trainerDetailPhone", t.sdt || "Chưa cập nhật");
        setText("trainerDetailClients", `${t.clientCount ?? 0} hội viên`);
        setText("trainerDetailSessions", `${t.sessCount ?? 0} buổi dạy`);

        const trainerDeleteInput = document.getElementById("trainerDeleteMaHlv");
        if (trainerDeleteInput) trainerDeleteInput.value = t.maHlv || "";

        openModal("modalTrainerDetail");
    } catch (e) {
        console.error("Không đọc được hồ sơ HLV:", e);
    }
}

function bookScheduleWithCurrentTrainer() {
    if (!activeTrainerDetail) return;
    closeModal("modalTrainerDetail");
    const select = document.getElementById("createScheduleMaHlv");
    if (select && activeTrainerDetail.maHlv) {
        select.value = String(activeTrainerDetail.maHlv);
    }
    openModal("modalCreateSchedule");
}

function filterScheduleByCurrentTrainer() {
    if (!activeTrainerDetail) return;
    const trainerName = activeTrainerDetail.hoTen || "";
    closeModal("modalTrainerDetail");
    const searchInput = document.getElementById("scheduleSearchInput");
    if (searchInput) {
        searchInput.value = trainerName;
        filterScheduleRows(trainerName);
        document.getElementById("scheduleSectionAnchor")?.scrollIntoView({ behavior: "smooth" });
    }
}

let currentInvoiceMethodFilter = "";
let currentInvoiceSearchQuery = "";

function applyInvoiceFilters() {
    const q = currentInvoiceSearchQuery;
    const mFilter = currentInvoiceMethodFilter.toLowerCase();
    let visibleCount = 0;

    document.querySelectorAll("#invoicesVisualGrid .member-grid-card").forEach((card) => {
        const method = (card.getAttribute("data-method") || "").toLowerCase();
        const searchBlob = (card.getAttribute("data-search") || card.innerText || "").toLowerCase();
        const matchesMethod = !mFilter || method === mFilter;
        const matchesQuery = !q || searchBlob.includes(q);
        const show = matchesMethod && matchesQuery;
        card.style.display = show ? "flex" : "none";
        if (show) visibleCount++;
    });

    const emptyBanner = document.getElementById("invoiceFilterEmpty");
    if (emptyBanner) {
        emptyBanner.style.display = visibleCount === 0 ? "block" : "none";
    }
}

function filterInvoiceRows(query) {
    currentInvoiceSearchQuery = (query || "").toLowerCase().trim();
    applyInvoiceFilters();
}

function filterInvoicesByMethod(method, btn) {
    document.querySelectorAll(".invoice-filter-btn").forEach((b) => b.classList.remove("active"));
    if (btn) btn.classList.add("active");
    currentInvoiceMethodFilter = (method || "").trim();
    applyInvoiceFilters();
}

function openInvoiceDetailFromCard(el) {
    if (!el) return;
    const raw = el.getAttribute("data-invoice");
    const photo = el.getAttribute("data-photo") || "";
    if (!raw) return;

    try {
        const hd = JSON.parse(raw);
        const setText = (id, val) => {
            const node = document.getElementById(id);
            if (node) node.textContent = val;
        };

        const cover = document.getElementById("invDetailCover");
        if (cover && photo) cover.src = photo;

        setText("invDetailCode", `Hóa đơn #${hd.maHd}`);
        setText("invDetailMethodBadge", hd.phuongThuc || "Chuyển khoản");
        setText("invDetailMember", hd.tenHoiVien || "Hội viên");
        setText("invDetailAmount", `+${Number(hd.soTien || 0).toLocaleString("vi-VN")} đ`);
        setText("invDetailDesc", hd.loaiGd || "-");
        setText("invDetailMonth", hd.thangNam || "-");
        setText("invDetailDate", hd.ngayTtText || "-");

        const memberLink = document.getElementById("invDetailMemberLink");
        if (memberLink && hd.maHv) {
            memberLink.href = `/Home/Members?memberId=${hd.maHv}`;
        }

        openModal("modalInvoiceDetail");
    } catch (e) {
        console.error("Không đọc được chi tiết hóa đơn:", e);
    }
}

let activePackageDetail = null;

function openPackageDetailFromCard(el) {
    if (!el) return;
    const raw = el.getAttribute("data-package");
    const photo = el.getAttribute("data-photo") || "";
    if (!raw) return;

    try {
        const g = JSON.parse(raw);
        activePackageDetail = g;
        const setText = (id, val) => {
            const node = document.getElementById(id);
            if (node) node.textContent = val;
        };

        const cover = document.getElementById("pkgDetailCover");
        if (cover && photo) cover.src = photo;

        setText("pkgDetailTitle", g.tenGoi || "Gói tập Vertix");
        setText("pkgDetailPrice", `${Number(g.gia || 0).toLocaleString("vi-VN")} đ`);
        setText("pkgDetailDays", `${g.thoiHanNgay ?? 0} ngày`);
        setText("pkgDetailPt", `${g.soBuoiPt ?? 0} buổi HLV`);
        setText("pkgDetailPoints", `+${g.diemThuong ?? 0} pts`);
        setText("pkgDetailEnrolled", `${g.enrolledCount ?? 0} hội viên`);
        setText("pkgDetailDesc", g.moTa || "Quyền lợi tập luyện toàn khu vực CLB.");

        const pkgDel = document.getElementById("pkgDetailDeleteId");
        if (pkgDel) pkgDel.value = g.maGoi || "";

        openModal("modalPackageDetail");
    } catch (e) {
        console.error("Không đọc được chi tiết gói tập:", e);
    }
}

function enrollFromPackageDetail() {
    if (!activePackageDetail) return;
    closeModal("modalPackageDetail");
    const select = document.getElementById("renewMaGoi");
    if (select && activePackageDetail.maGoi) {
        select.value = String(activePackageDetail.maGoi);
    }
    openModal("modalQuickEnroll");
}

function openAddPackageModal() {
    const setVal = (id, val) => {
        const el = document.getElementById(id);
        if (el) el.value = val;
    };
    const title = document.getElementById("pkgFormTitle");
    if (title) title.textContent = "Thêm Gói tập mới";
    setVal("pkgFormMaGoi", "0");
    setVal("pkgFormTenGoi", "");
    setVal("pkgFormThoiHan", "30");
    setVal("pkgFormGia", "950000");
    setVal("pkgFormSoBuoiPt", "2");
    setVal("pkgFormDiemThuong", "500");
    setVal("pkgFormMoTa", "");
    openModal("modalAddPackage");
}

function editCurrentPackageDetail() {
    if (!activePackageDetail) return;
    closeModal("modalPackageDetail");
    const setVal = (id, val) => {
        const el = document.getElementById(id);
        if (el) el.value = val ?? "";
    };
    const title = document.getElementById("pkgFormTitle");
    if (title) title.textContent = "Cập nhật Gói tập";
    setVal("pkgFormMaGoi", activePackageDetail.maGoi || 0);
    setVal("pkgFormTenGoi", activePackageDetail.tenGoi || "");
    setVal("pkgFormThoiHan", activePackageDetail.thoiHanNgay ?? 30);
    setVal("pkgFormGia", activePackageDetail.gia ?? 0);
    setVal("pkgFormSoBuoiPt", activePackageDetail.soBuoiPt ?? 0);
    setVal("pkgFormDiemThuong", activePackageDetail.diemThuong ?? 0);
    setVal("pkgFormMoTa", activePackageDetail.moTa || "");
    openModal("modalAddPackage");
}

function openAddTrainerModal() {
    const setVal = (id, val) => {
        const el = document.getElementById(id);
        if (el) el.value = val;
    };
    const title = document.getElementById("trainerFormTitle");
    if (title) title.textContent = "Thêm Huấn luyện viên mới";
    setVal("trainerFormMaHlv", "0");
    setVal("trainerFormHoTen", "");
    setVal("trainerFormChuyenMon", "");
    setVal("trainerFormSdt", "");
    setVal("trainerFormKinhNghiem", "3");
    setVal("trainerFormTrangThai", "Đang làm việc");
    openModal("modalSaveTrainer");
}

function editCurrentTrainerDetail() {
    if (!activeTrainerDetail) return;
    closeModal("modalTrainerDetail");
    const setVal = (id, val) => {
        const el = document.getElementById(id);
        if (el) el.value = val ?? "";
    };
    const title = document.getElementById("trainerFormTitle");
    if (title) title.textContent = "Cập nhật Huấn luyện viên";
    setVal("trainerFormMaHlv", activeTrainerDetail.maHlv || 0);
    setVal("trainerFormHoTen", activeTrainerDetail.hoTen || "");
    setVal("trainerFormChuyenMon", activeTrainerDetail.chuyenMon || "");
    setVal("trainerFormSdt", activeTrainerDetail.sdt || "");
    setVal("trainerFormKinhNghiem", activeTrainerDetail.kinhNghiemNam ?? 1);
    setVal("trainerFormTrangThai", activeTrainerDetail.trangThai || "Đang làm việc");
    openModal("modalSaveTrainer");
}

function filterGenericTable(tableId, query) {
    const q = (query || "").toLowerCase().trim();
    document.querySelectorAll(`#${tableId} tbody tr`).forEach((row) => {
        row.style.display = row.innerText.toLowerCase().includes(q) ? "" : "none";
    });
}

function openEditMemberModal(hv) {
    document.getElementById("editMaHv").value = hv.maHv;
    document.getElementById("editHoTen").value = hv.hoTen || "";
    document.getElementById("editSdt").value = hv.sdt || "";
    document.getElementById("editEmail").value = hv.email || "";
    document.getElementById("editGioiTinh").value = hv.gioiTinh || "Nam";
    document.getElementById("editMaGoi").value = hv.maGoiHienTai || "";
    document.getElementById("editMaHlv").value = hv.maHlv || "";
    document.getElementById("editHang").value = hv.hangThanhVien || "Silver";
    document.getElementById("editTrangThai").value = hv.trangThai || "Hoạt động";
    const expInput = document.getElementById("editNgayHetHan");
    if (expInput) expInput.value = hv.ngayHetHanValue || "";
    openModal("modalEditMember");
}

function openModal(id) {
    const el = document.getElementById(id);
    if (el) el.classList.add("open");
}

function closeModal(id) {
    const el = document.getElementById(id);
    if (el) el.classList.remove("open");
}

function saveGeminiKey() {
    const input = document.getElementById("geminiKeyInput");
    if (input) {
        localStorage.setItem("vertix_gemini_api_key", input.value.trim());
        closeModal("modalGeminiKey");
        alert("Đã lưu Gemini API Key trên trình duyệt (để trống nếu muốn dùng ML.NET Offline AI).");
    }
}

const aiChatHistory = [];

function escapeChatHtml(str) {
    return (str || "")
        .replace(/&/g, "&amp;")
        .replace(/</g, "&lt;")
        .replace(/>/g, "&gt;")
        .replace(/"/g, "&quot;")
        .replace(/'/g, "&#39;");
}

function formatChatReplyHtml(text) {
    const safe = escapeChatHtml(text || "Không có phản hồi.");
    return safe
        .replace(/(^|\n)[*-]\s+/g, "$1• ")
        .replace(/\*\*([^*\n]+)\*\*/g, "<strong>$1</strong>")
        .replace(/\*([^*\s][^*\n]*?)\*/g, "<em>$1</em>");
}

async function sendAiChatMessage(overridePrompt) {
    const input = document.getElementById("aiChatInput");
    const box = document.getElementById("aiChatMessages");
    if (!box) return;

    const msg = (overridePrompt || input?.value || "").trim();
    if (!msg) return;
    if (!overridePrompt && input) input.value = "";

    const userBubble = document.createElement("div");
    userBubble.className = "chat-bubble user";
    userBubble.textContent = msg;
    box.appendChild(userBubble);

    const typing = document.createElement("div");
    typing.className = "chat-bubble bot";
    typing.textContent = "Đang phân tích dữ liệu SQL Server & ML.NET...";
    box.appendChild(typing);
    box.scrollTop = box.scrollHeight;

    try {
        const apiKey = localStorage.getItem("vertix_gemini_api_key") || "";
        const resp = await fetch("/Home/AskAi", {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({
                message: msg,
                geminiApiKey: apiKey,
                history: aiChatHistory.slice(-10)
            })
        });
        const data = await resp.json();
        typing.innerHTML = "";
        const textNode = document.createElement("div");
        textNode.innerHTML = formatChatReplyHtml(data.reply || "Không có phản hồi.");
        const meta = document.createElement("div");
        meta.className = "chat-meta";
        meta.textContent = `Engine: ${data.engineUsed} • Intent: ${data.detectedIntent || "GENERAL"}`;
        typing.appendChild(textNode);
        typing.appendChild(meta);

        if (data.reply && data.engineUsed !== "Error") {
            aiChatHistory.push({ role: "user", text: msg });
            aiChatHistory.push({ role: "model", text: data.reply });
            if (aiChatHistory.length > 12) {
                aiChatHistory.splice(0, aiChatHistory.length - 12);
            }
        }
    } catch (err) {
        typing.textContent = "Lỗi kết nối ChatBoxAI: " + err;
    }
    box.scrollTop = box.scrollHeight;
}
