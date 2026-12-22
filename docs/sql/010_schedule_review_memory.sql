-- Run once before deploying the review-memory endpoint.
-- Disabled rows retain only a revision so older devices cannot restore deleted votes.
BEGIN;
CREATE TABLE IF NOT EXISTS public."ScheduleReviewMemory" (
    "UserId" uuid PRIMARY KEY REFERENCES public."User" ("Id") ON DELETE CASCADE,
    "Version" uuid NOT NULL,
    "Enabled" boolean NOT NULL,
    "Votes" jsonb NOT NULL DEFAULT '[]'::jsonb,
    CONSTRAINT "CK_ScheduleReviewMemory_Votes" CHECK (
        jsonb_typeof("Votes") = 'array'
        AND jsonb_array_length("Votes") <= 20
        AND ("Enabled" OR "Votes" = '[]'::jsonb)
    )
);
-- Only the trusted Backend connection should access this table, never the public Data API.
ALTER TABLE public."ScheduleReviewMemory" ENABLE ROW LEVEL SECURITY;
COMMIT;
