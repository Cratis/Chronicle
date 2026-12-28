<!-- cratis-ai-managed: skills/cratis-screenplay-streams-and-consistency/references/streams-example.md -->
# Example: streams, constraints and a recorded rule

## Contents

- Course enrollment model
- What this example proves

## Course enrollment model

This design-mode course-enrollment example shows separate stream identities, cross-stream payload references, uniqueness constraints and an active-state view. It records rather than enforces the capacity rule. The payload-key fan-in remains refused even with `command reads protected`; read [consistency and concurrency](consistency-and-concurrency.md) before choosing an enforcement boundary. To enforce the limit instead, record a second fact on the course and count that ([Limit a count across event sources](consistency-and-concurrency.md#limit-a-count-across-event-sources)).

The example is intentionally not binding-ready: `reads` and the `concurrency` block are PLAY0271; a `require` over the view is PLAY0268. Keep the `pii` marker for the email concept. Compliance markers are not the reason this example refuses binding.

```screenplay expect PLAY0516 test=unbound
// The capacity rule is NOT enforced in the model (see the slice description).

domain Acme.Academy

concept MemberId     : Uuid                    // event source id of one member stream
concept CourseId     : Uuid                    // event source id of one course stream
concept EnrollmentId : Uuid                 // event source id of one enrollment stream
concept Email        : String pii
  pii reason "Identifies a person"
  validate
    not empty message "An email is required"

policy IsAuthenticated
  require authenticated
policy IsCoordinator
  require role "Coordinator"
persona Coordinator
  description "Schedules courses and manages enrollments. Cannot: change member contact details"
  policy IsAuthenticated
  policy IsCoordinator

module Membership
  description "Who our members are"
  authorize IsAuthenticated
  feature Members
    slice StateChange RegisterMember
      description "A person becomes a member; the email address is unique across members"
      command RegisterMember
        memberId MemberId identifier
        email    Email
        name     String
        authorize IsCoordinator
        produces event MemberRegistered
          email Email = email
          name  String = name
      constraint UniqueMemberEmail
        unique email on MemberRegistered
        ignore casing
      screen RegisterMember
        action RegisterMember for screen
      specification RegisteringAMember
        given caller
          authenticated
          role "Coordinator"
        when RegisterMember
          memberId = "6f1c2a8e-0b1d-4d55-9a3e-2f6a7c1d0e11"
          email    = "kari@example.com"
          name     = "Kari"
        then MemberRegistered
          for "6f1c2a8e-0b1d-4d55-9a3e-2f6a7c1d0e11"
          email = "kari@example.com"
          name  = "Kari"
      specification RefusingARegistrationWithoutTheCoordinatorRole
        given caller
          authenticated
        when RegisterMember
          memberId = "6f1c2a8e-0b1d-4d55-9a3e-2f6a7c1d0e11"
          email    = "kari@example.com"
          name     = "Kari"
        then denied
      specification RefusingAnEmailAnotherMemberHolds
        given caller
          authenticated
          role "Coordinator"
        given MemberRegistered
          for "6f1c2a8e-0b1d-4d55-9a3e-2f6a7c1d0e11"
          email = "kari@example.com"
          name  = "Kari"
        when RegisterMember
          memberId = "7b2d3c9f-1c2e-4e66-8b4f-3a7b8d2e1f22"
          email    = "kari@example.com"
          name     = "Kari Two"
        then error "Constraint 'UniqueMemberEmail' is violated: another event source already holds the constrained value."

module Courses
  description "Courses and who attends them"
  authorize IsAuthenticated
  feature Enrollment
    authorize IsCoordinator
    slice StateChange OpenCourse
      command OpenCourse
        courseId CourseId identifier
        seats    Int
        produces event CourseOpened
          seats Int = seats
      screen OpenCourse
        action OpenCourse for screen
      specification OpeningACourse
        given caller
          authenticated
          role "Coordinator"
        when OpenCourse
          courseId = "a4e7c1d2-3b5f-4a6e-9c8d-7f1e2d3c4b02"
          seats    = 12
        then CourseOpened
          for "a4e7c1d2-3b5f-4a6e-9c8d-7f1e2d3c4b02"
          seats = 12
      specification RefusingOpeningACourseWithoutTheCoordinatorRole
        given caller
          authenticated
        when OpenCourse
          courseId = "a4e7c1d2-3b5f-4a6e-9c8d-7f1e2d3c4b02"
          seats    = 12
        then denied

    slice StateView CourseAvailability
      description "Open seats per course, built from enrollment and withdrawal facts. A lagging view: usable for display and as stated intent, not as a protected decision. It routes enrollment-stream facts to the course by a payload property (fan-in). A Chronicle protected decision read admits only a projection keyed directly by the event source id and refuses event-property routing, so this view cannot be guarded, and a concurrency scope on the course source would not see enrollment-stream appends. Consequence: two concurrent enrollments can both pass the capacity check and overbook the course. Redesign awaiting agreement (see consistency-and-concurrency.md section 3): record seat reservations as decisions on the course source (a seat-taken fact there, with enrollment reacting to it), or give each seat its own identity and claim it with a uniqueness constraint."
      readmodel CourseAvailability
        courseId  CourseId
        openSeats Int
      query CourseAvailabilityById => CourseAvailability optional
        by courseId CourseId
      projection CourseAvailabilityProjection => CourseAvailability
        from CourseOpened
          courseId  = $eventSourceId
          openSeats = seats
        from MemberEnrolled key courseId
          decrement openSeats
        from EnrollmentWithdrawn key courseId
          increment openSeats
      specification CountingOpenSeats
        given caller
          authenticated
          role "Coordinator"
        given CourseOpened
          for "a4e7c1d2-3b5f-4a6e-9c8d-7f1e2d3c4b02"
          seats = 12
        given MemberEnrolled
          for "0d3b9e2a-6c4f-4f1e-8b7a-5e2d1c3b4a01"
          courseId = "a4e7c1d2-3b5f-4a6e-9c8d-7f1e2d3c4b02"
          memberId = "6f1c2a8e-0b1d-4d55-9a3e-2f6a7c1d0e11"
        then query CourseAvailabilityById
          arguments
            courseId = "a4e7c1d2-3b5f-4a6e-9c8d-7f1e2d3c4b02"
          result
            openSeats = 11
      specification RefusingAvailabilityToAnOrdinaryMember
        given caller
          authenticated
        then query CourseAvailabilityById
          arguments
            courseId = "a4e7c1d2-3b5f-4a6e-9c8d-7f1e2d3c4b02"
        then denied

    slice StateChange EnrollMember
      description "Enforced at append: one active enrollment per member and course (composite unique constraint, released by withdrawal), and one MemberEnrolled per enrollment stream. A retry with the same enrollment ID after a lost reply cannot enroll twice; the composite constraint alone lets a source reclaim its own value. Constraint-index maintenance runs after commit; the append is already committed; if Chronicle refuses a later append while the index catches up, retry that later request unchanged with its original idempotency keys. NOT enforced in the model today: 'enrollments never exceed the course capacity'. The rule depends on other streams' state: `reads` is PLAY0271 and `require` over a view is PLAY0268 at binding. The enrollment-to-course fan-in cannot be protected as modeled (see the CourseAvailability slice): concurrent enrollments can overbook. Target enforcement is an open decision (consistency-and-concurrency.md section 3); the model stays as stated intent, recorded in STATE.md."
      command EnrollMember
        enrollmentId EnrollmentId identifier
        courseId     CourseId
        memberId     MemberId
        concurrency
          eventSource
        reads CourseAvailability as course by courseId   // stated intent, unprotected (PLAY0271 at binding)
        validate
          require course.openSeats > 0
            message "The course is full"                 // NOT enforced: the view lags (PLAY0268 at binding)
        produces event MemberEnrolled
          courseId CourseId = courseId          // cross-stream references are payload
          memberId MemberId = memberId
      constraint OneActiveEnrollmentPerMemberAndCourse
        unique courseId, memberId on MemberEnrolled
        released by EnrollmentWithdrawn
      constraint EnrolOnce
        unique event MemberEnrolled
      screen EnrollMember
        action EnrollMember for screen
      specification EnrollingAMember
        given caller
          authenticated
          role "Coordinator"
        given CourseOpened
          for "a4e7c1d2-3b5f-4a6e-9c8d-7f1e2d3c4b02"
          seats = 12
        when EnrollMember
          enrollmentId = "0d3b9e2a-6c4f-4f1e-8b7a-5e2d1c3b4a01"
          courseId     = "a4e7c1d2-3b5f-4a6e-9c8d-7f1e2d3c4b02"
          memberId     = "6f1c2a8e-0b1d-4d55-9a3e-2f6a7c1d0e11"
        then MemberEnrolled
          for "0d3b9e2a-6c4f-4f1e-8b7a-5e2d1c3b4a01"
          courseId = "a4e7c1d2-3b5f-4a6e-9c8d-7f1e2d3c4b02"
          memberId = "6f1c2a8e-0b1d-4d55-9a3e-2f6a7c1d0e11"
      specification RefusingARetriedEnrollment
        given caller
          authenticated
          role "Coordinator"
        given CourseOpened
          for "a4e7c1d2-3b5f-4a6e-9c8d-7f1e2d3c4b02"
          seats = 12
        given MemberEnrolled
          for "0d3b9e2a-6c4f-4f1e-8b7a-5e2d1c3b4a01"
          courseId = "a4e7c1d2-3b5f-4a6e-9c8d-7f1e2d3c4b02"
          memberId = "6f1c2a8e-0b1d-4d55-9a3e-2f6a7c1d0e11"
        when EnrollMember
          enrollmentId = "0d3b9e2a-6c4f-4f1e-8b7a-5e2d1c3b4a01"
          courseId     = "a4e7c1d2-3b5f-4a6e-9c8d-7f1e2d3c4b02"
          memberId     = "6f1c2a8e-0b1d-4d55-9a3e-2f6a7c1d0e11"
        then error "Constraint 'EnrolOnce' is violated: the event source already has the constrained event."

      specification RefusingAnEnrollmentWithoutTheCoordinatorRole
        given caller
          authenticated
        when EnrollMember
          enrollmentId = "0d3b9e2a-6c4f-4f1e-8b7a-5e2d1c3b4a01"
          courseId     = "a4e7c1d2-3b5f-4a6e-9c8d-7f1e2d3c4b02"
          memberId     = "6f1c2a8e-0b1d-4d55-9a3e-2f6a7c1d0e11"
        then denied
      specification RefusingASecondActiveEnrollmentUnderANewId
        given caller
          authenticated
          role "Coordinator"
        given CourseOpened
          for "a4e7c1d2-3b5f-4a6e-9c8d-7f1e2d3c4b02"
          seats = 12
        given MemberEnrolled
          for "0d3b9e2a-6c4f-4f1e-8b7a-5e2d1c3b4a01"
          courseId = "a4e7c1d2-3b5f-4a6e-9c8d-7f1e2d3c4b02"
          memberId = "6f1c2a8e-0b1d-4d55-9a3e-2f6a7c1d0e11"
        when EnrollMember
          enrollmentId = "1e4c0f3b-7d5a-4a2f-9c8b-6f3e2d4c5b12"
          courseId     = "a4e7c1d2-3b5f-4a6e-9c8d-7f1e2d3c4b02"
          memberId     = "6f1c2a8e-0b1d-4d55-9a3e-2f6a7c1d0e11"
        then error "Constraint 'OneActiveEnrollmentPerMemberAndCourse' is violated: another event source already holds the constrained value."
      specification ReEnrollingAfterWithdrawal
        given caller
          authenticated
          role "Coordinator"
        given CourseOpened
          for "a4e7c1d2-3b5f-4a6e-9c8d-7f1e2d3c4b02"
          seats = 12
        given MemberEnrolled
          for "0d3b9e2a-6c4f-4f1e-8b7a-5e2d1c3b4a01"
          courseId = "a4e7c1d2-3b5f-4a6e-9c8d-7f1e2d3c4b02"
          memberId = "6f1c2a8e-0b1d-4d55-9a3e-2f6a7c1d0e11"
        given EnrollmentWithdrawn
          for "0d3b9e2a-6c4f-4f1e-8b7a-5e2d1c3b4a01"
          courseId = "a4e7c1d2-3b5f-4a6e-9c8d-7f1e2d3c4b02"
        when EnrollMember
          enrollmentId = "1e4c0f3b-7d5a-4a2f-9c8b-6f3e2d4c5b12"
          courseId     = "a4e7c1d2-3b5f-4a6e-9c8d-7f1e2d3c4b02"
          memberId     = "6f1c2a8e-0b1d-4d55-9a3e-2f6a7c1d0e11"
        then MemberEnrolled
          for "1e4c0f3b-7d5a-4a2f-9c8b-6f3e2d4c5b12"
          courseId = "a4e7c1d2-3b5f-4a6e-9c8d-7f1e2d3c4b02"
          memberId = "6f1c2a8e-0b1d-4d55-9a3e-2f6a7c1d0e11"

    slice StateChange WithdrawEnrollment
      description "NOT enforced in the model today: a withdrawal must name an existing active enrollment of the same course. `courseId` is only a routing reference supplied by the caller, so without this check a wrong course would restore a seat elsewhere, and a withdrawal of an enrollment that does not exist would invent a free seat. Stated as `reads` + `require` over ActiveEnrollmentEntry (PLAY0271/PLAY0268 at binding). Target enforcement: a protected decision read of the enrollment (it is keyed directly by the enrollment source id, so it qualifies). Requirements to test in the target: withdrawing an unknown enrollment is rejected; withdrawing with another course is rejected; a correct withdrawal restores one seat."
      command WithdrawEnrollment
        enrollmentId EnrollmentId identifier
        courseId     CourseId
        reads ActiveEnrollmentEntry as enrollment by enrollmentId   // stated intent, unprotected
        validate
          require enrollment.courseId == courseId
            message "The enrollment does not belong to that course"   // NOT enforced today
        produces event EnrollmentWithdrawn
          courseId CourseId = courseId
      constraint WithdrawOnce
        unique event EnrollmentWithdrawn
      screen WithdrawEnrollment
        action WithdrawEnrollment for screen
      specification WithdrawingAnEnrollment
        given caller
          authenticated
          role "Coordinator"
        given MemberEnrolled
          for "0d3b9e2a-6c4f-4f1e-8b7a-5e2d1c3b4a01"
          courseId = "a4e7c1d2-3b5f-4a6e-9c8d-7f1e2d3c4b02"
          memberId = "6f1c2a8e-0b1d-4d55-9a3e-2f6a7c1d0e11"
        when WithdrawEnrollment
          enrollmentId = "0d3b9e2a-6c4f-4f1e-8b7a-5e2d1c3b4a01"
          courseId     = "a4e7c1d2-3b5f-4a6e-9c8d-7f1e2d3c4b02"
        then EnrollmentWithdrawn
          for "0d3b9e2a-6c4f-4f1e-8b7a-5e2d1c3b4a01"
          courseId = "a4e7c1d2-3b5f-4a6e-9c8d-7f1e2d3c4b02"
      specification RefusingAWithdrawalWithoutTheCoordinatorRole
        given caller
          authenticated
        when WithdrawEnrollment
          enrollmentId = "0d3b9e2a-6c4f-4f1e-8b7a-5e2d1c3b4a01"
          courseId     = "a4e7c1d2-3b5f-4a6e-9c8d-7f1e2d3c4b02"
        then denied
      specification RefusingASecondWithdrawal
        given caller
          authenticated
          role "Coordinator"
        given MemberEnrolled
          for "0d3b9e2a-6c4f-4f1e-8b7a-5e2d1c3b4a01"
          courseId = "a4e7c1d2-3b5f-4a6e-9c8d-7f1e2d3c4b02"
          memberId = "6f1c2a8e-0b1d-4d55-9a3e-2f6a7c1d0e11"
        given EnrollmentWithdrawn
          for "0d3b9e2a-6c4f-4f1e-8b7a-5e2d1c3b4a01"
          courseId = "a4e7c1d2-3b5f-4a6e-9c8d-7f1e2d3c4b02"
        when WithdrawEnrollment
          enrollmentId = "0d3b9e2a-6c4f-4f1e-8b7a-5e2d1c3b4a01"
          courseId     = "a4e7c1d2-3b5f-4a6e-9c8d-7f1e2d3c4b02"
        then error "The enrollment does not belong to that course"
      specification AppendingASecondWithdrawal
        given MemberEnrolled
          for "0d3b9e2a-6c4f-4f1e-8b7a-5e2d1c3b4a01"
          courseId = "a4e7c1d2-3b5f-4a6e-9c8d-7f1e2d3c4b02"
          memberId = "6f1c2a8e-0b1d-4d55-9a3e-2f6a7c1d0e11"
        given EnrollmentWithdrawn
          for "0d3b9e2a-6c4f-4f1e-8b7a-5e2d1c3b4a01"
          courseId = "a4e7c1d2-3b5f-4a6e-9c8d-7f1e2d3c4b02"
        when append EnrollmentWithdrawn
          for "0d3b9e2a-6c4f-4f1e-8b7a-5e2d1c3b4a01"
          courseId = "a4e7c1d2-3b5f-4a6e-9c8d-7f1e2d3c4b02"
        then error "Constraint 'WithdrawOnce' is violated: the event source already has the constrained event."

    slice StateView ActiveEnrollment
      description "An active enrollment is present until withdrawal; the facts stay in history."
      readmodel ActiveEnrollmentEntry
        enrollmentId EnrollmentId
        courseId     CourseId
        memberId     MemberId
      query ActiveEnrollmentById => ActiveEnrollmentEntry optional
        by enrollmentId EnrollmentId
      projection ActiveEnrollments => ActiveEnrollmentEntry
        from MemberEnrolled
          enrollmentId = $eventSourceId
          courseId     = courseId
          memberId     = memberId
        remove with EnrollmentWithdrawn
      specification ShowingAnActiveEnrollment
        given caller
          authenticated
          role "Coordinator"
        given MemberEnrolled
          for "0d3b9e2a-6c4f-4f1e-8b7a-5e2d1c3b4a01"
          courseId = "a4e7c1d2-3b5f-4a6e-9c8d-7f1e2d3c4b02"
          memberId = "6f1c2a8e-0b1d-4d55-9a3e-2f6a7c1d0e11"
        then query ActiveEnrollmentById
          arguments
            enrollmentId = "0d3b9e2a-6c4f-4f1e-8b7a-5e2d1c3b4a01"
          result
            courseId = "a4e7c1d2-3b5f-4a6e-9c8d-7f1e2d3c4b02"
            memberId = "6f1c2a8e-0b1d-4d55-9a3e-2f6a7c1d0e11"
      specification RefusingEnrollmentDetailToAnOrdinaryMember
        given caller
          authenticated
        then query ActiveEnrollmentById
          arguments
            enrollmentId = "0d3b9e2a-6c4f-4f1e-8b7a-5e2d1c3b4a01"
        then denied
      specification RemovingAWithdrawnEnrollment
        given MemberEnrolled
          for "0d3b9e2a-6c4f-4f1e-8b7a-5e2d1c3b4a01"
          courseId = "a4e7c1d2-3b5f-4a6e-9c8d-7f1e2d3c4b02"
          memberId = "6f1c2a8e-0b1d-4d55-9a3e-2f6a7c1d0e11"
        when append EnrollmentWithdrawn
          for "0d3b9e2a-6c4f-4f1e-8b7a-5e2d1c3b4a01"
          courseId = "a4e7c1d2-3b5f-4a6e-9c8d-7f1e2d3c4b02"
        then no readmodel ActiveEnrollmentEntry for "0d3b9e2a-6c4f-4f1e-8b7a-5e2d1c3b4a01"
```

## What this example proves

The source documents the intended behavior. The recorded binding refusal means none of the included scenarios proves it. Verify the enforced claims and the capacity and withdrawal races against the target store.
