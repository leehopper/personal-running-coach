# How RunCoach works

A runner can request a plan, log what happened and see why the next workout changed. The API owns the training rules and the decision to change a plan. The model supplies structured proposals and the words the runner sees.

## Modules

- **Identity and settings** handle sign-in, the runner's display preference and their time zone. EF Core stores accounts and settings in PostgreSQL. The web app reports the device's time zone, and the API uses it to work out the runner's "today" for plans and chat. `App:TimeZone` covers a runner whose device has not reported one yet. The React client sends a session cookie and echoes the antiforgery request token on writes.
- **Training** has calculators for paces and heart-rate zones, but plan building does not use them yet, so the model writes the paces in a plan. Training also records workouts and compares actuals with the original prescription. The deviation engine reports pace-band, distance and duration differences. The escalation classifier combines a rolling deviation score, missed days and a cooldown. Weekly distance is a load signal. The code does not calculate an acute-to-chronic load ratio.
- **Coaching** collects onboarding answers, assembles context, sanitizes free text and calls Anthropic. Structured responses pass through typed validators. The conversation endpoint streams replies with server-sent events. A workout mentioned in chat stays a draft until the runner confirms it.

## Plan history

A Wolverine handler calls the plan generator with a snapshot of the runner's answers. The generator asks for an overall plan, four weekly templates and the first week's workouts. Later weeks have no workouts yet. Code checks the phase lengths and race horizon. It compares the detailed workouts with the template's run days and workout types. A correction can retry within configured limits.

Marten appends the events to a new plan stream in PostgreSQL. Its inline projection updates the plan the runner reads in the same transaction. Regeneration creates a new stream and links it to the previous plan. A separate projection holds the plan’s safety and adaptation messages. The conversation timeline combines these with the runner's own chat history.

## After a workout

EF Core saves the log, then the API queues a plan review and answers at once. Wolverine keeps the queue in Postgres, so a waiting review survives a restart. One runner's reviews run in order because each reads the score left by the last. The result is stored per log, and the web app polls `GET /api/v1/workouts/logs/{id}/review` until it settles, then reloads the plan and conversation. A run confirmed in chat takes the same path, and the coach's reply is posted when the review ends.

An unexpected fault is tried three times and then recorded as failed. A model failure, or an evaluation that runs for ten minutes, is recorded as failed straight away. Neither changes the saved log. Without an API key, a review that needs the model fails this way before any request is sent. A retry with the same idempotency key can start a failed review again without inserting another workout.

If the runner replaces the plan while a review waits, the review leaves the old plan alone and copies any safety message to the current one, because the conversation shows only the current plan's messages. An off-plan log has no prescription to compare. It leaves the plan alone.

The gate checks the sanitized notes and text metrics of every logged run, planned or not. Red triggers a scripted response and stops the review before a model call. Amber adds a referral before escalation, so the runner still sees it when a proposed change fails. For an off-plan log the scripted message is the whole response. It goes to the current plan's messages, or to the chat history when there is no plan. Chat also checks safety before classifying a message.

Outside the green tier the validator rejects a proposal that declares an increase in training load. The handler then measures the change itself and rejects any week that gains running distance. In the current week it also rejects more hard running, or a tempo run turned into intervals. The days still ahead are measured alone too, so a cut to a day that has passed cannot make room for more running. The measure does not cover faster paces. The prompt asks only for no net increase, so a proposal can follow it and still be rejected, which leaves the plan unchanged. The handler compares the model’s tier with the result from the gate.

An on-target run halves the rolling score. A missed key session can trigger a swap with a later day. A swap must avoid back-to-back hard sessions. If the score reaches three or a safe swap is impossible, the handler can ask Claude for a revised week.

The handler rejects a mismatch in the requested action, safety tier or weekly distance. It includes untouched workouts in the distance check. It computes the difference in code and appends the accepted change to the plan stream.

The safety gate uses keywords. A negated symptom can still trigger a rule. Unusual wording can evade one. These checks provide limited coverage.

## Eval cache

The 13 scenarios for Sam are adapted fixtures. The profile was revised after the answers were recorded, matching mentions in the answers were updated, and the request hashes were recomputed. The model did not answer the revised profile.

The eval suite builds the same requests as the recording path. Its disk cache groups responses by client, scenario, iteration and request hash. The hash depends on the messages and model metadata. A judge prompt may include the first model's reply, so an edit can invalidate both entries.

Eval tests run in Replay mode by default and make no model calls, even when an API key is present. A guard throws on an unexpected miss before a provider call. Some tests explicitly skip scenarios with no recording. A separate SHA-256 manifest checks the prompt files. It cannot detect changes to assembled runner data.

Only `EVAL_CACHE_MODE=Record` with a configured key calls Anthropic, and those calls are billed. Replaying an answer tests the surrounding code against that fixture. The same model can give a different answer today.
