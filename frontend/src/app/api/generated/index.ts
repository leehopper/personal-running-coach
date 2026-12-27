// Type-only exports let forms reuse schemas without registering endpoints.
import { z } from 'zod'

import { PostApiV1AuthRegisterBody } from './zod/auth/auth'
import { PostApiV1WorkoutsLogsBody } from './zod/workout-logs/workout-logs'

export const registerRequestSchema = PostApiV1AuthRegisterBody
export type RegisterRequest = z.infer<typeof registerRequestSchema>

export const createWorkoutLogRequestSchema = PostApiV1WorkoutsLogsBody
export type CreateWorkoutLogRequest = z.infer<typeof createWorkoutLogRequestSchema>

export type { CreateWorkoutLogResponseDto, WorkoutReviewDto } from './rtk/api'

export type {
  QueryWorkoutLogsRequestDto,
  QueryWorkoutLogsResponseDto,
  WorkoutLogDto,
  WorkoutLogSplitDto,
} from './rtk/api'

export type { PrescribedWorkoutDto } from './rtk/api'

export type {
  ConversationTurnsResponseDto,
  ConversationTurnDto,
  ConversationRole,
  EscalationLevel,
  SafetyTier,
  ReferralCategory,
  AdaptationKind,
  PlanAdaptationDiff,
  WorkoutChange,
  WeeklyTargetChange,
} from './rtk/api'

export type {
  StructuredLogDraft,
  RunnerDistanceUnit,
  ConfirmConversationalLogRequestDto,
  ConfirmConversationalLogResponseDto,
  ConversationMessageRequestDto,
} from './rtk/api'

export type { TimeZoneDto, UnitPreferenceDto } from './rtk/api'

export type {
  PrimaryGoalInputDto,
  TargetEventInputDto,
  CurrentFitnessInputDto,
  WeeklyScheduleInputDto,
  InjuryHistoryInputDto,
  PreferencesInputDto,
  PrimaryGoalAnswer,
  TargetEventAnswer,
  CurrentFitnessAnswer,
  WeeklyScheduleAnswer,
  InjuryHistoryAnswer,
  PreferencesAnswer,
} from './rtk/api'

export const completionStatusSchema = createWorkoutLogRequestSchema.shape.completionStatus
export type CompletionStatus = z.infer<typeof completionStatusSchema>

/**
 * `as const` enum-shaped object paired with {@link CompletionStatus} so the
 * logging form and history surfaces read `CompletionStatus.Complete` instead of
 * the magic integer `0`. Values mirror the C# `CompletionStatus` enum on the
 * wire (no `JsonStringEnumConverter`); the Zod union above enforces the same
 * `0 | 1 | 2` set at the validation seam. Kept in lockstep with the backend by
 * the same bidirectional guard used for {@link PreferredUnits}.
 */
export const CompletionStatus = {
  Complete: 0,
  Partial: 1,
  Skipped: 2,
} as const satisfies Record<string, CompletionStatus>

type _CompletionStatusConstMembers = (typeof CompletionStatus)[keyof typeof CompletionStatus]
type _CompletionStatusUnionMinusConst = Exclude<CompletionStatus, _CompletionStatusConstMembers>
type _CompletionStatusExhaustive = _CompletionStatusUnionMinusConst extends never ? true : never
export const _completionStatusExhaustivenessGuard: _CompletionStatusExhaustive = true

export type WorkoutReviewStatus = import('./rtk/api').WorkoutReviewStatus

export const WorkoutReviewStatus = {
  Pending: 0,
  Reviewed: 1,
  Failed: 2,
} as const satisfies Record<string, WorkoutReviewStatus>

type _WorkoutReviewStatusConstMembers =
  (typeof WorkoutReviewStatus)[keyof typeof WorkoutReviewStatus]
type _WorkoutReviewStatusUnionMinusConst = Exclude<
  WorkoutReviewStatus,
  _WorkoutReviewStatusConstMembers
>
type _WorkoutReviewStatusExhaustive = _WorkoutReviewStatusUnionMinusConst extends never
  ? true
  : never
export const _workoutReviewStatusExhaustivenessGuard: _WorkoutReviewStatusExhaustive = true

export type PreferredUnits = import('./rtk/api').PreferredUnits

export const PreferredUnits = {
  Kilometers: 0,
  Miles: 1,
} as const satisfies Record<string, PreferredUnits>

type _PreferredUnitsConstMembers = (typeof PreferredUnits)[keyof typeof PreferredUnits]
type _PreferredUnitsUnionMinusConst = Exclude<PreferredUnits, _PreferredUnitsConstMembers>
type _PreferredUnitsExhaustive = _PreferredUnitsUnionMinusConst extends never ? true : never
export const _preferredUnitsExhaustivenessGuard: _PreferredUnitsExhaustive = true
