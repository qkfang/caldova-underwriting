# Scenarios

> **Underwriting Team in a Day** — Caldova Life (fictional). Five cases, each taking a different path through the underwriting operation. Dates are in November 2026. People, policies and premiums are fictional; run any of them in the [Underwriting Workbench](../src/backend/Components/Pages/Workbench.razor) at `/workbench?case=<case number>`.

| # | Case | Life insured | Path | Outcome | Approver |
|---|---|---|---|---|---|
| 1 | `UW-20261116-NB001` | Josh Nguyen, 31 | STP new business (adviser portal) | ✅ Accepted — standard (STP) | STP mandate |
| 2 | `UW-20261117-NB002` | Sarah Mitchell, 46 | Medical referral, GP report by email, follow-ups | 🟠 Counter-offer — loadings | Sophie Turner |
| 3 | `UW-20261118-ALT003` | David Okafor, 52 | Business cover increase, facultative reinsurance | ✅ Increase accepted — standard (facultative) | Helen Zhao |
| 4 | `UW-20261119-NB004` | Ryan Walsh, 38 | Paper application (AI/OCR), self-employed income protection | 🟠 Counter-offer — modified terms | Sophie Turner |
| 5 | `UW-20261120-NB005` | Emma Lawson, 41 | GP report shows an investigation under way | 🔵 Postponed — awaiting results | Sophie Turner |

---

## 1. Josh Nguyen — STP new business

**Application.** Mon 16 Nov 2026, adviser portal, Amelia Park (Harbourside Risk Advisers). Josh, 31, software engineer, salary $135,000, BMI 23.4, never smoked. Life and TPD (own occupation) $900,000, income protection $7,000 a month (90-day wait, to 65). Every health and lifestyle answer is "No".

**Path.** Adviser portal → customer master (no match, new record) → rules engine: every STP mandate check passes → Tessa's plan confirms STP → Isla's agent issues policy `CL-6104821` in policy admin, generates the acceptance letter (with cooling-off) and updates CRM → Quinn's agent reviews it as part of the 1-in-20 STP sample.

**Point out.** No person touches the case, yet it's still audited end to end. The agents add value even on clean cases: the in-good-order checklist, the customer match and the QA review.

## 2. Sarah Mitchell — medical referral with follow-ups

**Application.** Tue 17 Nov 2026. Sarah, 46, teacher, salary $124,000. Life $1.5m, TPD $1m, trauma $250,000, income protection $7,000 a month. Discloses treated high blood pressure (perindopril since Mar 2023), BMI 33.1, and her father's heart attack at 58. Existing default group cover of $210,000 through Teachers First Super.

**Path.** Rules engine refers (disclosures; life and TPD total $1.71m above the STP limit; evidence required). Evan's agent explains the requirements — a **blood profile** (grid: age 41–50, $1m–$2m) and a **GP report** (disclosed hypertension) — and the timeline replays the follow-up: reminder to the practice on business day 3 (Fri 20 Nov), the report arriving by email on Tue 24 Nov and **document capture extracting** the readings (138/86, 142/88, 136/84). Mira's agent (medical) and Fiona's agent (financial) work **in parallel**: hypertension controlled under 140/90 (+25%), BMI 32.5–34.9 (+25%), family history with her own risk factor (trauma +25%); all sums insured within limits. Sophie's agent recommends a counter-offer and routes it to **Sophie Turner** (loading above +50%).

**Outcome.** Life and TPD +50%, trauma +75%, income protection +50%; reviewable after 2 years with readings under 135/85 and BMI under 32.5. The counter-offer letter explains each term in plain English, with the right to the information relied on (10 business days), review and complaints.

## 3. David Okafor — business cover increase, facultative

**Application.** Wed 18 Nov 2026, alteration through the adviser portal, Liam O'Connor (Coastline Business Risk). David, 52, managing director and 25% owner of Okafor Civil Pty Ltd, revalued at $14.0m. Buy-sell life from $2.0m to $3.5m and TPD from $1.5m to $3.0m, plus new key person life and TPD of $1.0m owned by the company. Existing group cover of $400,000 through Westpoint Super.

**Path.** Customer master totals the life: **life $4.9m, TPD $4.4m**. Grid (age 51–60, over $3m): medical examination, blood profile and resting ECG — all normal; cholesterol controlled on treatment (standard). Fiona's agent justifies buy-sell at 25% × $14.0m = $3.5m and key person at 5 × the $280,000 package = $1.4m. The totals are above the Southern Cross Re treaty's automatic acceptance limits (life $4m, TPD $3m), so Rhys's agent builds and submits the **facultative referral** `SCR-F-26-1187`; the reinsurer accepts at standard rates. Facultative cases need the **Chief Underwriter**, so the gate routes to **Helen Zhao**.

**Outcome.** Increase applied to `CL-4471902`; key person policy `CL-6105033` issued to the company; alteration confirmation sent.

## 4. Ryan Walsh — paper application, self-employed

**Application.** A 14-page paper form posted by Priya Shah (Westgate Advice Group), received Thu 19 Nov 2026 and **extracted by document capture (AI/OCR)** — two low-confidence handwritten fields checked by Nadia. Ryan, 38, self-employed electrician, net business income $118,000 (prior year $104,000). Life and TPD (own occupation) $800,000, income protection **$9,000 a month** (30-day wait). Discloses a lumbar disc bulge in Mar 2024 (physio only, symptom-free since Jun 2024), daily nicotine vaping and amateur motocross racing. A lapsed 2017 policy is matched in the customer master.

**Path.** Fiona's agent: occupation class B (own-occupation TPD up to $1m — OK); income protection issue limit is 70% × $118,000 ÷ 12 = **$6,850 a month** (rounded down to $50) — so $9,000 is reduced, with APRA's claim-time 90%/70% context explained. Mira's agent: **lumbar spine exclusion** on TPD and income protection (12–35 months symptom-free, reviewable from Jun 2027), **motor sport exclusion** on TPD and income protection, **life +$2.00 per mille**, and **smoker rates** for vaping (a rate basis, not a loading). Per mille and a reduced benefit need the **Senior Underwriter**.

**Outcome.** Counter-offer with modified terms; each change explained with how to have it reviewed.

## 5. Emma Lawson — postponed, investigation under way

**Application.** Fri 20 Nov 2026, adviser portal, Priya Shah. Emma, 41, marketing manager, salary $145,000. Life and TPD (own occupation) $1.2m, trauma $400,000. All health answers "No", including "awaiting tests or investigations". Existing group cover of $150,000 through Southbank Super.

**Path.** Grid: blood profile (age 41–50, $1m–$2m) and, because trauma is $300,000+ at 41+, a **GP report**. The report arrives by email on Wed 25 Nov: a finding on examination on Mon 2 Nov with imaging and a specialist appointment booked, no diagnosis yet. Evan's agent flags the difference from the application **neutrally** ("may have been a misunderstanding; please confirm with Emma; the decision doesn't depend on it"). Mira's agent recommends **postpone, not decline**. Sophie approves.

**Outcome.** All covers postponed; application held open 90 days; reassessed within 5 business days of the results. The letter goes within the Life Code's 5 business days, carries no medical detail (offered through her GP), and confirms her group cover in super is unaffected. Quinn's agent notes the clarification as a follow-up — not a misrepresentation finding.
