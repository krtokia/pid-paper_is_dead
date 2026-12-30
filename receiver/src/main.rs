use sha2::{Digest, Sha256};
use std::{
    env,
    fs::{File, OpenOptions},
    io::{self, Error, ErrorKind, Read, Write},
    path::Path,
    sync::mpsc::{self, Receiver, TryRecvError},
    thread,
    time::{Duration, Instant},
};
use tempfile::TempPath;

const IDLE: Duration = Duration::from_secs(90);
type Summary = (u64, String);

fn signature(reader: &mut impl Read) -> io::Result<Summary> {
    let mut hash = Sha256::new();
    let count = io::copy(reader, &mut hash)?;
    Ok((count, format!("{:x}", hash.finalize())))
}

fn verify(path: &Path, reference: &Path) -> io::Result<Summary> {
    let actual = signature(&mut File::open(path)?)?;
    if actual != signature(&mut File::open(reference)?)? {
        return Err(Error::other("length or SHA-256 mismatch"));
    }
    Ok(actual)
}

fn newline(input: impl Read) -> io::Result<()> {
    for byte in io::BufReader::new(input).bytes() {
        if byte? == b'\n' {
            return Ok(());
        }
    }
    Err(Error::other("stdin closed without a newline"))
}

enum End {
    Count(u64),
    Manual(Receiver<io::Result<()>>),
}

impl End {
    fn manual() -> Self {
        let (tx, rx) = mpsc::channel();
        thread::spawn(move || {
            let _ = tx.send(newline(io::stdin().lock()));
        });
        Self::Manual(rx)
    }
}

fn receive(
    mut port: impl Read,
    mut file: impl Write,
    end: End,
    idle: Duration,
) -> io::Result<Summary> {
    let mut buf = [0; 16384];
    let mut hash = Sha256::new();
    let mut count = 0;
    let mut last = Instant::now();
    let mut finishing = false;
    loop {
        let limit = match &end {
            End::Count(n) if count == *n => break,
            End::Count(n) => (n - count).min(buf.len() as u64) as usize,
            End::Manual(rx) => {
                if !finishing {
                    match rx.try_recv() {
                        Ok(result) => {
                            result?;
                            finishing = true;
                        }
                        Err(TryRecvError::Empty) => (),
                        Err(TryRecvError::Disconnected) => {
                            return Err(Error::other("stdin reader lost"));
                        }
                    }
                }
                buf.len()
            }
        };
        if last.elapsed() >= idle {
            return Err(Error::new(
                ErrorKind::TimedOut,
                "serial inactivity limit reached",
            ));
        }
        match port.read(&mut buf[..limit]) {
            Ok(0) => return Err(Error::new(ErrorKind::UnexpectedEof, "serial disconnect")),
            Ok(n) => {
                last = Instant::now();
                file.write_all(&buf[..n])?;
                hash.update(&buf[..n]);
                count += n as u64;
            }
            Err(e) if e.kind() == ErrorKind::Interrupted => continue,
            // Drain any queued data after an explicit finish request.
            Err(e) if e.kind() == ErrorKind::TimedOut => {
                if finishing {
                    break;
                }
            }
            Err(e) => return Err(e),
        }
    }
    if count == 0 {
        return Err(Error::other("empty capture"));
    }
    file.flush()?;
    Ok((count, format!("{:x}", hash.finalize())))
}

fn publish(
    output: &Path,
    capture: impl FnOnce(&mut File) -> io::Result<Summary>,
) -> io::Result<Summary> {
    if output.try_exists()? {
        return Err(ErrorKind::AlreadyExists.into());
    }
    let mut name = output.as_os_str().to_owned();
    name.push(".part");
    let mut options = OpenOptions::new();
    options.create_new(true).write(true);
    #[cfg(windows)]
    std::os::windows::fs::OpenOptionsExt::share_mode(&mut options, 1); // FILE_SHARE_READ
    let file = options.open(&name)?;
    let part = TempPath::try_from_path(name)?;
    // Close the handle before either cleanup or publication on Windows.
    let mut file = file;
    let result = capture(&mut file)?;
    file.sync_all()?;
    drop(file);
    part.persist_noclobber(output).map_err(|e| e.error)?;
    Ok(result)
}

fn size(s: &str) -> io::Result<Option<u64>> {
    if s == "manual" {
        return Ok(None);
    }
    if s.bytes().all(|b| b.is_ascii_digit())
        && let Ok(n @ 1..) = s.parse()
    {
        return Ok(Some(n));
    }
    Err(Error::other(
        "expected positive decimal byte count or manual",
    ))
}

fn main() -> Result<(), Box<dyn std::error::Error>> {
    let args: Vec<_> = env::args_os().skip(1).collect();
    let (count, hash) = match args.as_slice() {
        [cmd] if cmd == "list" => {
            for port in serialport::available_ports()? {
                writeln!(io::stdout(), "{}", port.port_name)?;
            }
            return Ok(());
        }
        [cmd, path, reference] if cmd == "verify" => verify(path.as_ref(), reference.as_ref())?,
        [cmd, port, path, mode] if cmd == "capture" => {
            let count = size(mode.to_str().ok_or("invalid size")?)?;
            let name = port.to_str().ok_or("invalid port")?;
            publish(path.as_ref(), |file| {
                let mut serial = serialport::new(name, 115200)
                    .timeout(Duration::from_millis(100))
                    .open()?;
                serial.write_data_terminal_ready(true)?;
                let end = count.map_or_else(End::manual, End::Count);
                writeln!(io::stdout(), "READY")?;
                io::stdout().flush()?;
                receive(serial, file, end, IDLE)
            })?
        }
        _ => return Err(
            "usage: pid-receiver list | capture PORT OUTPUT BYTES|manual | verify FILE REFERENCE"
                .into(),
        ),
    };
    writeln!(io::stdout(), "BYTES={count} SHA256={hash}")?;
    Ok(())
}

#[cfg(test)]
mod tests;
