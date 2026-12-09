# CEMS Capstone Recording Checklist

Use this as an outline while preparing the required Capstone videos. The product use cases must be demonstrated on the deployed URL, not localhost. Do not read a script; the instructions allow using a checklist or outline.

## Product demonstration (5–7 minutes)

Aim for the rubric's approximate 30-second segments; the demo may be cut or time-lapsed to fit the required duration.

- [ ] **Scaffolding (30s):** Show `git clone`, `dotnet restore`, `dotnet build`, and `dotnet test` completing successfully.
- [ ] **CI (30s):** Show a GitHub Actions CI run triggered by a commit or button and its passing build/tests.
- [ ] **CD (30s):** Show the GitHub Actions deployment job and successful remote release.
- [ ] **UC-001 (30s):** On the deployed URL, browse/search/filter/page the event catalog and open Event Details.
- [ ] **UC-002 (30s):** Register a new account, log in, show protected access, and log out.
- [ ] **UC-003 (30s):** Register as a Participant for an event and verify its availability changes.
- [ ] **UC-004 (30s):** Show the Participant's registration list, cancel a registration, and verify capacity is released.
- [ ] **UC-005 (30s):** Show owned-event management: create a draft, publish, edit, cancel, and delete an eligible draft.
- [ ] **UC-006 (30s):** Show event registrations, current count, and remaining capacity.
- [ ] **UC-007 (30s):** As Administrator, grant/remove Organizer membership and create/edit/delete a Category.
- [ ] **UC-008 (30s):** Show the Administrator's cross-owner event list, paging, and cancellation of an eligible published event.

Demonstration users and events may be prepared before recording. Use non-sensitive test data and never show credentials or secrets.

## Code and architecture walkthrough (10–15 minutes)

- [ ] **Successful registration (5–8 min):** As an authenticated Participant, register for an eligible future Published Event. Trace the browser POST through routing/middleware, Identity/authentication, anti-forgery, controller and business checks (time/status/capacity), transaction or Event-row locking, database persistence, confirmation/redirect, and updated count.
- [ ] **Duplicate rejection (3–4 min):** Attempt a registration when already registered. Trace the application duplicate check and database duplicate guard, show the refusal/feedback, and prove the count did not increase and no duplicate row was persisted. Open the registration page in two tabs before the first registration if needed.
- [ ] **Foreign Organizer denial (2–3 min):** Sign in with an Organizer-only account and request another Organizer's non-published event by changing the ID in the URL. Trace role enforcement, lookup, and owner predicate; show no event details are disclosed and explain why the response is 404 rather than 403.

## Before submission

- [ ] Keep the code walkthrough continuous with a readable IDE/browser view and webcam picture-in-picture showing your face; do not read a script. The product demo may be edited or time-lapsed.
- [ ] Add closed captions to both videos, set the spoken language, review/correct generated captions, and confirm a readable, selectable caption track exists. Upload corrected captions manually if automatic captions fail.
- [ ] Confirm both videos have clear audio and video and show no passwords, connection strings, tokens, private personal data, or other secrets.
- [ ] Confirm the GitHub repository is public and the YouTube videos are public or unlisted.
- [ ] Test the repository and video links in an incognito/private browser window.
- [ ] Submit the repository link, demo video link, code-walkthrough video link, and any other required evidence in the designated course location.

The concurrent-last-seat and safe unexpected-error scenarios are optional bonus scenarios; they must be demonstrated and explained for bonus credit.
