module.exports = {
  extends: ['@commitlint/config-conventional'],
  // Dependabot commit bodies contain long URLs and release notes that exceed the
  // body line length limit; their headers are generated in the conventional format.
  ignores: [(message) => message.includes('Signed-off-by: dependabot[bot]')],
};
