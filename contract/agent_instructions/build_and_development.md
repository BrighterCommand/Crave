# Build and Development Commands

> **Stub from Crave.** This file is part of the `.agent_instructions` contract: Crave's skills
> read it for this project's own rules. Crave created it because the project had none, and never
> overwrites it. Answer the questions under each heading, then delete them and this note. Keep the
> headings: skills cite them by name.

Skills never hard-code a build or test command: they run the ones this file names. Give each as a
command block that works from the repository root, on every operating system contributors use.

## Building the Solution

- How do you build everything? How do you build one project?

## Running Tests

- How do you run all tests?
- How do you run the tests of one project?
- How do you run one test, or the tests matching a name? (`/tdd:test-first`, `/spec:implement`,
  `/bugfix:test` and `/bugfix:verify` use this to run the test they just
  wrote.)
- What does a run whose filter matches no tests do: pass, fail, or fail with a particular exit
  code or message? (The skills above treat "no tests matched" as a setup error, not as RED, so
  they need to recognise it.)
- How do you collect code coverage?
- Which tests need infrastructure, and what command runs them? If a project-local skill runs them,
  name it here.

## Development Environment

- What must be running for development or integration tests (containers, emulators, services), and
  how do you start and stop it?

## Merge train

`/pr:merge-train` reads this section. Leave it out if the project never merges a batch of pull
requests; the command then asks for the label and skips the combined build.

- Which label marks a pull request as done and ready to merge?
- Which merge method does the project use: merge commit, squash or rebase?
- Which command builds the combined result of several pull requests, and which tests can run with
  no infrastructure (no containers, brokers or cloud services) to check they work together? Give
  commands that run from the repository root. Say "none" to skip the combined build.
