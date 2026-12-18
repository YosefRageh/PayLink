(() => {
  "use strict";

  const API_DEFAULT = window.location.origin;
  const $ = (selector) => document.querySelector(selector);
  const state = {
    apiBase: (() => { const saved = localStorage.getItem("paylinkApiBase"); return !saved || ["http://localhost:8080", "http://localhost:8081"].includes(saved) ? API_DEFAULT : saved; })(),
    quote: null,
    selectedFile: null,
    idempotencyKey: null,
    requestFingerprint: null,
    toastTimer: null,
    topUpIdempotencyKey: null,
    topUpFingerprint: null,
    currentAccount: (() => {
      try { return JSON.parse(localStorage.getItem("paylinkAccount") || "null"); }
      catch { return null; }
    })()
  };

  const apiUrl = (path) => `${state.apiBase.replace(/\/+$/, "")}${path}`;
  const setFeedback = (element, message, type = "") => {
    element.textContent = message;
    element.className = `inline-feedback${type ? ` ${type}` : ""}`;
  };
  const safeJson = (value) => {
    if (typeof value === "string") {
      try { return JSON.stringify(JSON.parse(value), null, 2); } catch { return value; }
    }
    try { return JSON.stringify(value ?? {}, null, 2); } catch { return String(value); }
  };
  const parseResponse = async (response) => {
    const raw = await response.text();
    if (!raw) return { statusCode: response.status, body: null };
    try { return { statusCode: response.status, body: JSON.parse(raw) }; }
    catch { return { statusCode: response.status, body: raw }; }
  };
  const responseBody = (parsed) => parsed.body ?? { statusCode: parsed.statusCode, message: "The API returned an empty response." };
  const showToast = (message) => {
    const toast = $("#toast");
    toast.textContent = message;
    toast.classList.add("show");
    window.clearTimeout(state.toastTimer);
    state.toastTimer = window.setTimeout(() => toast.classList.remove("show"), 2800);
  };
  const isGuid = (value) => /^[0-9a-f]{8}-[0-9a-f]{4}-[1-8][0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/i.test(value.trim());
  const getPaymentPayload = () => ({
    walletId: $("#walletId").value.trim(),
    billerServiceId: $("#billerServiceId").value.trim(),
    amount: Number($("#amount").value),
    agentUserId: $("#agentUserId").value.trim() || null
  });
  const validatePayment = (payload) => {
    if (!isGuid(payload.walletId)) return "Enter a valid Wallet ID (UUID).";
    if (!isGuid(payload.billerServiceId)) return "Select a valid biller service.";
    if (payload.agentUserId && !isGuid(payload.agentUserId)) return "Enter a valid Agent ID (UUID), or leave it blank.";
    if (!Number.isFinite(payload.amount) || payload.amount <= 0) return "Enter an amount greater than zero.";
    return "";
  };

  async function checkHealth() {
    const dot = $("#healthDot");
    const pillText = $("#healthText");
    const metric = $("#systemMetric");
    const description = $("#systemDescription");
    const foot = $("#systemFoot");
    const miniDot = $("#systemMiniDot");
    dot.className = "status-dot status-unknown";
    pillText.textContent = "Checking API";
    metric.textContent = "Checking";
    description.textContent = "Connecting to the PayLink API";
    foot.textContent = "Waiting for response";
    miniDot.style.background = "#d2a04c";
    $("#apiAddress").textContent = state.apiBase;

    // Opening index.html directly is a design preview, not an API-hosted session.
    if (window.location.protocol === "file:") {
      pillText.textContent = "Preview mode";
      metric.textContent = "Preview mode";
      description.textContent = "Open through a local web server to test the API";
      foot.textContent = "API check is paused in file preview";
      return;
    }

    try {
      const response = await fetch(apiUrl("/health"), { method: "GET", headers: { "Accept": "application/json" } });
      const parsed = await parseResponse(response);
      if (!response.ok) throw new Error(`Health endpoint returned HTTP ${response.status}.`);
      dot.className = "status-dot status-up";
      pillText.textContent = "API connected";
      metric.textContent = "Operational";
      description.textContent = "PayLink health endpoint responded";
      foot.textContent = "Connection is responding";
      miniDot.style.background = "#399866";
    } catch (error) {
      dot.className = "status-dot status-down";
      pillText.textContent = "API unavailable";
      metric.textContent = "Not connected";
      description.textContent = error.message || "Could not reach the API";
      foot.textContent = "Check API and CORS settings";
      miniDot.style.background = "#c65d55";
    }
  }

  async function requestQuote(event) {
    event.preventDefault();
    const feedback = $("#quoteFeedback");
    const payload = getPaymentPayload();
    const validation = validatePayment(payload);
    if (validation) {
      setFeedback(feedback, validation, "error");
      return;
    }

    const button = $("#quoteButton");
    button.disabled = true;
    button.innerHTML = "Calculating quote…";
    setFeedback(feedback, "Sending quote request to PayLink…");
    $("#submitPayment").disabled = true;

    try {
      const response = await fetch(apiUrl("/api/payments/quote"), {
        method: "POST",
        headers: { "Content-Type": "application/json", "Accept": "application/json" },
        body: JSON.stringify({ billerServiceId: payload.billerServiceId, amount: payload.amount })
      });
      const parsed = await parseResponse(response);
      if (!response.ok) {
        const detail = (parsed.body && typeof parsed.body === "object" && parsed.body.error) ? parsed.body.error : (typeof parsed.body === "string" ? parsed.body : `Request failed with HTTP ${response.status}.`);
        throw new Error(`Quote request failed (HTTP ${response.status}). ${detail}`);
      }
      state.quote = { payload, response: responseBody(parsed) };
      state.idempotencyKey = null;
      state.requestFingerprint = null;
      $("#quoteEmpty").classList.add("hidden");
      $("#quoteResult").classList.remove("hidden");
      renderPaymentSummary($("#quoteJson"), responseBody(parsed), "quote");
      $("#submitPayment").disabled = false;
      setFeedback(feedback, "Quote received. Review the API response before submitting.", "success");
      showToast("Fee quote received.");
    } catch (error) {
      state.quote = null;
      $("#quoteResult").classList.add("hidden");
      $("#quoteEmpty").classList.remove("hidden");
      setFeedback(feedback, error.message, "error");
    } finally {
      button.disabled = false;
      button.innerHTML = 'Get fee quote <span>→</span>';
    }
  }

  async function submitPayment() {
    const feedback = $("#quoteFeedback");
    const payload = getPaymentPayload();
    const validation = validatePayment(payload);
    if (validation) {
      setFeedback(feedback, validation, "error");
      return;
    }
    if (!state.quote) {
      setFeedback(feedback, "Request a new fee quote before submitting payment.", "error");
      return;
    }
    if (JSON.stringify(state.quote.payload) !== JSON.stringify(payload)) {
      setFeedback(feedback, "Payment details changed after the quote. Request a new quote before submitting.", "error");
      state.quote = null;
      $("#submitPayment").disabled = true;
      return;
    }
    const fingerprint = JSON.stringify(payload);
    if (!state.idempotencyKey || state.requestFingerprint !== fingerprint) {
      state.idempotencyKey = (crypto.randomUUID ? crypto.randomUUID() : `${Date.now()}-${Math.random().toString(16).slice(2)}`);
      state.requestFingerprint = fingerprint;
    }

    const button = $("#submitPayment");
    button.disabled = true;
    button.textContent = "Submitting…";
    setFeedback(feedback, "Submitting payment request…");
    try {
      const response = await fetch(apiUrl("/api/payments"), {
        method: "POST",
        headers: {
          "Content-Type": "application/json",
          "Accept": "application/json",
          "Idempotency-Key": state.idempotencyKey
        },
        body: JSON.stringify(payload)
      });
      const parsed = await parseResponse(response);
      $("#paymentResponsePanel").classList.remove("hidden");
      renderPaymentSummary($("#paymentResponseJson"), responseBody(parsed), response.ok ? "payment" : "error");
      $("#paymentResponseTag").textContent = response.ok ? `HTTP ${response.status} · Response received` : `HTTP ${response.status} · Request failed`;
      if (!response.ok) {
        const detail = (parsed.body && typeof parsed.body === "object" && parsed.body.error) ? parsed.body.error : (typeof parsed.body === "string" ? parsed.body : `Request failed with HTTP ${response.status}.`);
        throw new Error(`Payment request failed. ${detail}`);
      }
      const paymentResult = responseBody(parsed);
      if (paymentResult.paymentId) {
        try {
          const historyResponse = await fetch(apiUrl(`/api/payments/${encodeURIComponent(paymentResult.paymentId)}/history`), { headers: { Accept: "application/json" } });
          const historyParsed = await parseResponse(historyResponse);
          if (historyResponse.ok && Array.isArray(historyParsed.body)) {
            renderPaymentSummary($("#paymentResponseJson"), paymentResult, "payment", historyParsed.body);
          }
        } catch { /* Payment result remains available even if history refresh fails. */ }
      }
      setFeedback(feedback, "Payment request processed. Review the status and history below.", "success");
      state.idempotencyKey = null;
      state.requestFingerprint = null;
      if (state.currentAccount?.walletId && state.currentAccount.walletId === payload.walletId) await refreshWallet();
      showToast("Payment response received.");
    } catch (error) {
      setFeedback(feedback, `${error.message} You can retry with the same request; the idempotency key is preserved.`, "error");
      $("#paymentResponsePanel").classList.remove("hidden");
      $("#paymentResponseTag").textContent = "Request error";
      renderPaymentSummary($("#paymentResponseJson"), { error: error.message }, "error");
    } finally {
      button.disabled = false;
      button.innerHTML = 'Submit payment <span>→</span>';
    }
  }

  function clearPayment() {
    $("#paymentForm").reset();
    state.quote = null;
    state.idempotencyKey = null;
    state.requestFingerprint = null;
    $("#quoteResult").classList.add("hidden");
    $("#quoteEmpty").classList.remove("hidden");
    $("#paymentResponsePanel").classList.add("hidden");
    $("#submitPayment").disabled = true;
    setFeedback($("#quoteFeedback"), "");
  }

  function showSelectedFile(file) {
    state.selectedFile = file;
    const selected = $("#selectedFile");
    if (!file) {
      selected.classList.add("hidden");
      selected.textContent = "";
      $("#reconcileButton").disabled = true;
      return;
    }
    selected.classList.remove("hidden");
    selected.textContent = `▣  ${file.name}  ·  ${(file.size / 1024).toFixed(1)} KB`;
    $("#reconcileButton").disabled = false;
  }

  function renderReconciliationResult(target, body, httpStatus, failed = false) {
    target.replaceChildren();
    target.className = "reconciliation-result";

    const make = (tag, className, text) => {
      const element = document.createElement(tag);
      if (className) element.className = className;
      if (text !== undefined && text !== null) element.textContent = String(text);
      return element;
    };
    const read = (object, name) => {
      if (!object || typeof object !== "object") return undefined;
      const key = Object.keys(object).find(item => item.toLowerCase() === name.toLowerCase());
      return key ? object[key] : undefined;
    };
    const formatLabel = (value) => value
      .replace(/([a-z0-9])([A-Z])/g, "$1 $2")
      .replace(/[_-]+/g, " ")
      .replace(/\b\w/g, character => character.toUpperCase());
    const formatValue = (value) => {
      if (value === null || value === undefined || value === "") return "â€”";
      if (Array.isArray(value)) return value.map(item => String(item)).join(", ");
      if (typeof value === "object") return Object.entries(value)
        .map(([key, item]) => `${formatLabel(key)}: ${item === null || item === undefined ? "â€”" : String(item)}`)
        .join(" Â· ");
      return String(value);
    };

    if (failed || !body || typeof body !== "object" || Array.isArray(body)) {
      const message = typeof body === "string"
        ? body
        : (read(body, "error") || read(body, "message") || "The reconciliation request could not be completed.");
      const panel = make("div", "recon-result-message is-error");
      panel.append(make("span", "recon-result-message-icon", "!"));
      const content = make("div", "recon-result-message-content");
      content.append(make("strong", "", "Reconciliation not completed"));
      content.append(make("p", "", message));
      if (httpStatus) content.append(make("span", "recon-result-http", `HTTP ${httpStatus}`));
      panel.append(content);
      target.append(panel);
      return;
    }

    const totalRecords = Number(read(body, "totalRecords") ?? 0);
    const matchedRecords = Number(read(body, "matchedRecords") ?? 0);
    const discrepancyValue = read(body, "discrepancies");
    const discrepancies = Array.isArray(discrepancyValue) ? discrepancyValue : [];
    const isMatched = discrepancies.length === 0;

    const overview = make("div", `recon-result-overview ${isMatched ? "is-success" : "is-warning"}`);
    const mark = make("span", "recon-result-overview-mark", isMatched ? "âœ“" : "!");
    const overviewText = make("div", "recon-result-overview-text");
    overviewText.append(make("strong", "", isMatched ? "Reconciliation completed" : "Review required"));
    overviewText.append(make("p", "", isMatched
      ? "All settlement records matched the PayLink records."
      : "Some settlement records need to be reviewed."));
    const badge = make("span", "recon-result-badge", isMatched ? "Matched" : "Discrepancies found");
    overview.append(mark, overviewText, badge);
    target.append(overview);

    const stats = make("div", "recon-result-stats");
    [
      ["Total records", totalRecords],
      ["Matched", matchedRecords],
      ["Discrepancies", discrepancies.length]
    ].forEach(([label, value]) => {
      const card = make("div", "recon-result-stat");
      card.append(make("span", "", label));
      card.append(make("strong", "", Number.isFinite(value) ? value : 0));
      stats.append(card);
    });
    target.append(stats);

    if (discrepancies.length > 0) {
      const section = make("section", "recon-result-discrepancies");
      section.append(make("h4", "", "Items to review"));
      discrepancies.forEach((item, index) => {
        const row = make("div", "recon-result-discrepancy");
        row.append(make("strong", "", `Discrepancy ${index + 1}`));
        if (item && typeof item === "object") {
          Object.entries(item).forEach(([key, value]) => {
            const field = make("div", "recon-result-discrepancy-field");
            field.append(make("span", "", formatLabel(key)));
            field.append(make("strong", "", formatValue(value)));
            row.append(field);
          });
        } else {
          row.append(make("p", "", formatValue(item)));
        }
        section.append(row);
      });
      target.append(section);
    }

    if (httpStatus) target.append(make("div", "recon-result-http", `Response received Â· HTTP ${httpStatus}`));
  }
  async function reconcile(event) {
    event.preventDefault();
    const feedback = $("#reconciliationFeedback");
    const file = state.selectedFile;
    if (!file) {
      setFeedback(feedback, "Choose a CSV settlement file first.", "error");
      return;
    }
    if (!file.name.toLowerCase().endsWith(".csv")) {
      setFeedback(feedback, "Only CSV files are accepted by this frontend.", "error");
      return;
    }
    const button = $("#reconcileButton");
    button.disabled = true;
    button.textContent = "Sending file…";
    setFeedback(feedback, "Uploading settlement file to PayLink…");
    try {
      const formData = new FormData();
      formData.append("settlementFile", file);
      const response = await fetch(apiUrl("/api/reconciliation/netco/reconcile"), {
        method: "POST",
        headers: { "Accept": "application/json" },
        body: formData
      });
      const parsed = await parseResponse(response);
      $("#reconciliationResponsePanel").classList.remove("hidden");
            renderReconciliationResult($("#reconciliationResponseJson"), responseBody(parsed), response.status, !response.ok);
      $("#reconciliationResponseTag").textContent = response.ok ? `HTTP ${response.status} · Response received` : `HTTP ${response.status} · Request failed`;
      if (!response.ok) {
        const detail = (parsed.body && typeof parsed.body === "object" && parsed.body.error) ? parsed.body.error : (typeof parsed.body === "string" ? parsed.body : `Request failed with HTTP ${response.status}.`);
        throw new Error(`Reconciliation failed. ${detail}`);
      }
      setFeedback(feedback, "The reconciliation endpoint returned a response. Review the result below.", "success");
      showToast("Reconciliation response received.");
    } catch (error) {
      setFeedback(feedback, error.message, "error");
      $("#reconciliationResponsePanel").classList.remove("hidden");
      $("#reconciliationResponseTag").textContent = "Request error";
            renderReconciliationResult($("#reconciliationResponseJson"), error.message, 0, true);
    } finally {
      button.disabled = false;
      button.innerHTML = 'Start reconciliation <span>→</span>';
    }
  }

  function openSettings() {
    $("#apiBaseInput").value = state.apiBase;
    $("#settingsModal").classList.remove("hidden");
    $("#apiBaseInput").focus();
  }
  function closeSettings() { $("#settingsModal").classList.add("hidden"); }
  function saveSettings() {
    const input = $("#apiBaseInput");
    let url;
    try { url = new URL(input.value.trim()); }
    catch { setFeedback($("#settingsFeedback"), "Enter a valid URL, including http:// or https://.", "error"); return; }
    if (!["http:", "https:"].includes(url.protocol)) {
      setFeedback($("#settingsFeedback"), "Only HTTP and HTTPS API URLs are supported.", "error");
      return;
    }
    state.apiBase = url.origin + url.pathname.replace(/\/+$/, "");
    localStorage.setItem("paylinkApiBase", state.apiBase);
    $("#apiAddress").textContent = state.apiBase;
    closeSettings();
    checkHealth();
    showToast("API connection settings saved.");
  }

  const formatMoney = (value) => `EGP ${Number(value || 0).toLocaleString("en-EG", { minimumFractionDigits: 2, maximumFractionDigits: 2 })}`;
  function renderPaymentSummary(container, data, mode = "payment", history = []) {
    container.replaceChildren();
    const payload = data && typeof data === "object" ? data : {};
    const root = document.createElement("div");
    root.className = "payment-data-summary-inner";

    if (payload.error) {
      const errorCard = document.createElement("div");
      errorCard.className = "payment-error-card";
      const heading = document.createElement("strong");
      heading.textContent = mode === "error" ? "Payment not completed" : "Request needs attention";
      const message = document.createElement("p");
      message.textContent = String(payload.error);
      errorCard.append(heading, message);
      root.appendChild(errorCard);
    }

    const addRow = (label, value, extraClass = "") => {
      const row = document.createElement("div");
      row.className = `payment-data-row${extraClass ? ` ${extraClass}` : ""}`;
      const name = document.createElement("span");
      name.className = "payment-data-label";
      name.textContent = label;
      const content = document.createElement("strong");
      content.className = "payment-data-value";
      content.textContent = value;
      row.append(name, content);
      root.appendChild(row);
    };

    if (payload.amount !== undefined) addRow("Bill amount", formatMoney(payload.amount));
    if (payload.fee !== undefined) addRow("Service fee", formatMoney(payload.fee));
    if (payload.total !== undefined) addRow("Total to pay", formatMoney(payload.total), "payment-data-total");

    if (payload.status) {
      const row = document.createElement("div");
      row.className = "payment-data-row";
      const label = document.createElement("span");
      label.className = "payment-data-label";
      label.textContent = "Payment status";
      const status = document.createElement("span");
      status.className = `payment-status-pill status-${String(payload.status).toLowerCase()}`;
      status.textContent = String(payload.status);
      row.append(label, status);
      root.appendChild(row);
    }

    if (payload.reference) addRow("Reference", String(payload.reference));
    if (payload.paymentId) addRow("Payment ID", String(payload.paymentId));

    if (Array.isArray(history) && history.length) {
      const historyBlock = document.createElement("div");
      historyBlock.className = "payment-history-block";
      const title = document.createElement("strong");
      title.textContent = "Payment history";
      historyBlock.appendChild(title);
      history.slice(0, 5).forEach((item) => {
        const line = document.createElement("p");
        const statusText = item.status || item.toStatus || item.eventType || "Update";
        const noteText = item.note || item.description || item.details || "";
        line.textContent = noteText ? `${statusText}: ${noteText}` : String(statusText);
        historyBlock.appendChild(line);
      });
      root.appendChild(historyBlock);
    }

    if (!root.childElementCount) {
      const empty = document.createElement("p");
      empty.className = "payment-summary-empty";
      empty.textContent = "No payment details were returned.";
      root.appendChild(empty);
    }

    container.appendChild(root);
  }

  async function loadBillerServices() {
    const select = $("#billerServiceId");
    if (!select) return;
    select.innerHTML = '<option value="">Loading biller services…</option>';
    try {
      const response = await fetch(apiUrl("/api/billers/services"), { headers: { Accept: "application/json" } });
      const parsed = await parseResponse(response);
      if (!response.ok) throw new Error(`Catalog request failed (HTTP ${response.status}).`);
      const services = Array.isArray(parsed.body) ? parsed.body : [];
      select.innerHTML = '<option value="">Select a biller service</option>';
      services.forEach((service) => {
        const option = document.createElement("option");
        option.value = service.billerServiceId;
        option.textContent = `${service.providerName} - ${service.serviceName} (${service.category})`;
        select.appendChild(option);
      });
      if (!services.length) select.innerHTML = '<option value="">No active services available</option>';
    } catch (error) {
      select.innerHTML = '<option value="">Biller catalog unavailable</option>';
      setFeedback($("#quoteFeedback"), error.message, "error");
    }
  }

  function setCurrentAccount(account) {
    state.currentAccount = account;
    localStorage.setItem("paylinkAccount", JSON.stringify(account));
    $("#walletIdDisplay").textContent = account.walletId;
    $("#walletId").value = account.walletId;
    $("#accountVerification").textContent = `Verification: ${account.verificationLevel || "Basic"}`;
    $("#verifyAccountButton").disabled = !account.userId || account.verificationLevel === "Verified";
    $("#topUpButton").disabled = false;
  }

  async function registerAccount(event) {
    event.preventDefault();
    const name = $("#accountName").value.trim();
    const phone = $("#accountPhone").value.trim();
    if (!name || !phone) {
      setFeedback($("#accountFeedback"), "Enter the customer's name and phone number.", "error");
      return;
    }

    const button = $("#registerAccountButton");
    button.disabled = true;
    button.textContent = "Creating account…";
    setFeedback($("#accountFeedback"), "Creating customer account and wallet…");
    try {
      const response = await fetch(apiUrl("/api/accounts/register"), {
        method: "POST",
        headers: { "Content-Type": "application/json", Accept: "application/json" },
        body: JSON.stringify({ name, phone })
      });
      const parsed = await parseResponse(response);
      if (!response.ok) throw new Error(typeof parsed.body === "string" ? parsed.body : (parsed.body?.error || `Account registration failed (HTTP ${response.status}).`));
      const account = responseBody(parsed);
      setCurrentAccount(account);
      $("#accountName").value = account.name;
      setFeedback($("#accountFeedback"), "Account and wallet created successfully.", "success");
      await refreshWallet();
      showToast("Customer wallet created.");
    } catch (error) {
      setFeedback($("#accountFeedback"), error.message, "error");
    } finally {
      button.disabled = false;
      button.innerHTML = 'Create account <span>→</span>';
    }
  }

  async function verifyCurrentAccount() {
    const userId = state.currentAccount?.userId;
    if (!userId) {
      setFeedback($("#accountFeedback"), "Create or select a customer account first.", "error");
      return;
    }

    const button = $("#verifyAccountButton");
    button.disabled = true;
    button.textContent = "Verifying…";
    try {
      const response = await fetch(apiUrl(`/api/accounts/${encodeURIComponent(userId)}/verify`), {
        method: "POST", headers: { Accept: "application/json" }
      });
      const parsed = await parseResponse(response);
      if (!response.ok) throw new Error(parsed.body?.error || `Verification failed (HTTP ${response.status}).`);
      state.currentAccount.verificationLevel = parsed.body.verificationLevel || "Verified";
      localStorage.setItem("paylinkAccount", JSON.stringify(state.currentAccount));
      $("#accountVerification").textContent = `Verification: ${state.currentAccount.verificationLevel}`;
      setFeedback($("#accountFeedback"), "Demo verification completed. Daily payment limit is now EGP 30,000.", "success");
      showToast("Account upgraded to Verified.");
    } catch (error) {
      setFeedback($("#accountFeedback"), error.message, "error");
    } finally {
      button.textContent = "Simulate verification";
      button.disabled = !state.currentAccount?.userId || state.currentAccount?.verificationLevel === "Verified";
    }
  }

  async function refreshWallet() {
    if (!state.currentAccount?.walletId) {
      $("#walletIdDisplay").textContent = "Create an account to get a wallet";
      $("#accountVerification").textContent = "Verification: Basic";
      $("#verifyAccountButton").disabled = true;
      $("#availableBalance").textContent = formatMoney(0);
      $("#heldBalance").textContent = formatMoney(0);
      $("#topUpButton").disabled = true;
      return;
    }
    try {
      const response = await fetch(apiUrl(`/api/wallets/${encodeURIComponent(state.currentAccount.walletId)}`), { headers: { Accept: "application/json" } });
      const parsed = await parseResponse(response);
      if (!response.ok) throw new Error(parsed.body?.error || `Wallet request failed (HTTP ${response.status}).`);
      const wallet = responseBody(parsed);
      $("#walletIdDisplay").textContent = wallet.walletId;
      $("#walletId").value = wallet.walletId;
      $("#availableBalance").textContent = formatMoney(wallet.availableBalance);
      $("#heldBalance").textContent = formatMoney(wallet.heldBalance);
      $("#topUpButton").disabled = false;
      await loadWalletTransactions();
      if ($("#walletFeedback").textContent === "") setFeedback($("#walletFeedback"), "Wallet is connected.", "success");
    } catch (error) {
      setFeedback($("#walletFeedback"), error.message, "error");
    }
  }

  async function loadWalletTransactions() {
    const container = $("#walletTransactions");
    if (!state.currentAccount?.walletId) return;
    try {
      const response = await fetch(apiUrl(`/api/wallets/${encodeURIComponent(state.currentAccount.walletId)}/transactions`), { headers: { Accept: "application/json" } });
      const parsed = await parseResponse(response);
      if (!response.ok) throw new Error(`Transactions request failed (HTTP ${response.status}).`);
      const entries = Array.isArray(parsed.body) ? parsed.body : [];
      container.replaceChildren();
      if (!entries.length) {
        const empty = document.createElement("p");
        empty.className = "muted-meta";
        empty.textContent = "No ledger entries yet. Add funds to start using the wallet.";
        container.appendChild(empty);
        return;
      }
      entries.slice(0, 12).forEach((entry) => {
        const row = document.createElement("div");
        row.className = "wallet-transaction-row";
        const details = document.createElement("div");
        const type = document.createElement("strong");
        type.textContent = entry.type;
        const date = document.createElement("small");
        date.textContent = new Date(entry.createdAtUtc).toLocaleString("en-EG");
        details.append(type, date);
        const amount = document.createElement("strong");
        amount.textContent = formatMoney(entry.amount);
        row.append(details, amount);
        container.appendChild(row);
      });
    } catch (error) {
      container.textContent = error.message;
    }
  }

  async function topUpWallet(event) {
    event.preventDefault();
    const walletId = state.currentAccount?.walletId;
    const amount = Number($("#topUpAmount").value);
    const method = $("#topUpMethod").value;
    if (!walletId) {
      setFeedback($("#walletFeedback"), "Create a customer account first.", "error");
      return;
    }
    if (!Number.isFinite(amount) || amount < 5 || amount > 10000) {
      setFeedback($("#walletFeedback"), "Top-up amount must be between EGP 5 and EGP 10,000.", "error");
      return;
    }
    const fingerprint = JSON.stringify({ walletId, amount, method });
    if (!state.topUpIdempotencyKey || state.topUpFingerprint !== fingerprint) {
      state.topUpIdempotencyKey = (crypto.randomUUID ? crypto.randomUUID() : `topup-${Date.now()}-${Math.random().toString(16).slice(2)}`);
      state.topUpFingerprint = fingerprint;
    }
    const button = $("#topUpButton");
    button.disabled = true;
    button.textContent = "Adding funds…";
    try {
      const response = await fetch(apiUrl(`/api/wallets/${encodeURIComponent(walletId)}/top-ups`), {
        method: "POST",
        headers: {
          "Content-Type": "application/json",
          Accept: "application/json",
          "Idempotency-Key": state.topUpIdempotencyKey
        },
        body: JSON.stringify({ amount, method })
      });
      const parsed = await parseResponse(response);
      if (!response.ok) throw new Error(parsed.body?.error || `Top-up failed (HTTP ${response.status}).`);
      setFeedback($("#walletFeedback"), `Top-up completed. Reference: ${responseBody(parsed).reference}`, "success");
      state.topUpIdempotencyKey = null;
      state.topUpFingerprint = null;
      $("#topUpForm").reset();
      await refreshWallet();
      showToast("Wallet funded successfully.");
    } catch (error) {
      setFeedback($("#walletFeedback"), error.message, "error");
    } finally {
      button.disabled = !state.currentAccount?.walletId;
      button.innerHTML = 'Add funds <span>→</span>';
    }
  }

  function setupTheme() {
    const stored = localStorage.getItem("paylinkTheme");

    if (stored === "dark") {
      document.body.classList.add("dark");
    }

    const setIcon = (isDark) => {
      const icon = $("#themeGlyph");

      icon.innerHTML = isDark
        ? '<path d="M20.2 15.2A8.5 8.5 0 0 1 8.8 3.8 8.6 8.6 0 1 0 20.2 15.2Z"/>'
        : '<circle cx="12" cy="12" r="4"/><path d="M12 2v2m0 16v2M4.93 4.93l1.42 1.42m11.3 11.3 1.42 1.42M2 12h2m16 0h2M4.93 19.07l1.42-1.42m11.3-11.3 1.42-1.42"/>';
    };

    setIcon(document.body.classList.contains("dark"));

    $("#themeButton").addEventListener("click", () => {
      document.body.classList.toggle("dark");

      const isDark = document.body.classList.contains("dark");
      localStorage.setItem("paylinkTheme", isDark ? "dark" : "light");

      setIcon(isDark);
    });
  }
  function setupNavigation() {
    const links = [...document.querySelectorAll(".nav-link")];
    const titles = { overview: "Overview", wallet: "My wallet", payments: "New payment", reconciliation: "Reconciliation" };
    links.forEach((link) => link.addEventListener("click", () => {
      links.forEach((item) => item.classList.toggle("is-active", item === link));
      $("#breadcrumbTitle").textContent = titles[link.dataset.section] || "Overview";
      document.body.classList.remove("nav-open");
      $("#menuButton").setAttribute("aria-expanded", "false");
    }));
    $("#menuButton").addEventListener("click", () => {
      const open = !document.body.classList.contains("nav-open");
      document.body.classList.toggle("nav-open", open);
      $("#menuButton").setAttribute("aria-expanded", String(open));
    });
    $("#mobileScrim").addEventListener("click", () => {
      document.body.classList.remove("nav-open");
      $("#menuButton").setAttribute("aria-expanded", "false");
    });
    const observer = new IntersectionObserver((entries) => {
      const visible = entries.filter((entry) => entry.isIntersecting).sort((a, b) => b.intersectionRatio - a.intersectionRatio)[0];
      if (!visible) return;
      const section = visible.target.id;
      links.forEach((link) => link.classList.toggle("is-active", link.dataset.section === section));
      $("#breadcrumbTitle").textContent = titles[section] || "Overview";
    }, { rootMargin: "-20% 0px -65% 0px", threshold: [0, .15, .4] });
    ["overview", "wallet", "payments", "reconciliation"].forEach((id) => observer.observe(document.getElementById(id)));
  }

  function init() {
    setupTheme();
    setupNavigation();
    $("#todayLabel").textContent = new Intl.DateTimeFormat("en-EG", { weekday: "short", day: "2-digit", month: "short", year: "numeric" }).format(new Date());
    $("#apiAddress").textContent = state.apiBase;
    $("#paymentForm").addEventListener("submit", requestQuote);
    $("#registerForm").addEventListener("submit", registerAccount);
    $("#topUpForm").addEventListener("submit", topUpWallet);
    $("#refreshWallet").addEventListener("click", refreshWallet);
    $("#verifyAccountButton").addEventListener("click", verifyCurrentAccount);
    $("#submitPayment").addEventListener("click", submitPayment);
    $("#clearPayment").addEventListener("click", clearPayment);
    $("#refreshHealth").addEventListener("click", checkHealth);
    $("#openSettings").addEventListener("click", openSettings);
    $("#closeSettings").addEventListener("click", closeSettings);
    $("#cancelSettings").addEventListener("click", closeSettings);
    $("#saveSettings").addEventListener("click", saveSettings);
    $("#settingsModal").addEventListener("click", (event) => { if (event.target.id === "settingsModal") closeSettings(); });
    $("#settlementFile").addEventListener("change", (event) => showSelectedFile(event.target.files[0] || null));
    $("#reconciliationForm").addEventListener("submit", reconcile);
    const uploadZone = $("#uploadZone");
    ["dragenter", "dragover"].forEach((name) => uploadZone.addEventListener(name, (event) => {
      event.preventDefault(); uploadZone.classList.add("dragging");
    }));
    ["dragleave", "drop"].forEach((name) => uploadZone.addEventListener(name, (event) => {
      event.preventDefault(); uploadZone.classList.remove("dragging");
    }));
    uploadZone.addEventListener("drop", (event) => {
      const file = event.dataTransfer.files[0];
      if (file) {
        $("#settlementFile").files = event.dataTransfer.files;
        showSelectedFile(file);
      }
    });
    checkHealth();
    loadBillerServices();
    if (state.currentAccount?.walletId) {
      $("#accountName").value = state.currentAccount.name || "";
      $("#walletIdDisplay").textContent = state.currentAccount.walletId;
      $("#walletId").value = state.currentAccount.walletId;
      $("#accountVerification").textContent = `Verification: ${state.currentAccount.verificationLevel || "Basic"}`;
      $("#verifyAccountButton").disabled = !state.currentAccount.userId || state.currentAccount.verificationLevel === "Verified";
      refreshWallet();
    }
  }

  document.addEventListener("DOMContentLoaded", init);
})();
